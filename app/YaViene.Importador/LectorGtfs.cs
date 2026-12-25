using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace YaViene.Importador;

public static class LectorGtfs
{
    private static readonly string[] Dias =
        ["sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday"]; // orden de DayOfWeek

    public static Gtfs Leer(Operador operador, Stream archivo)
    {
        using var zip = new ZipArchive(archivo, ZipArchiveMode.Read, leaveOpen: true);

        var routes = PorId(Tabla(zip, "routes.txt", f => new Route(
                f.Obligatorio("route_id"), f["route_short_name"], f["route_long_name"], int.Parse(f.Obligatorio("route_type")), f["route_color"].ToUpperInvariant()))
            .Where(r => operador.PrefijoLineas is null || r.RouteId.StartsWith(operador.PrefijoLineas, StringComparison.Ordinal)),
            r => r.RouteId);

        // Con prefijo se descartan los viajes de otras líneas; sin él se conservan todos para que el validador vea los huérfanos.
        var trips = PorId(Tabla(zip, "trips.txt", f => new Trip(
                f.Obligatorio("trip_id"), f.Obligatorio("route_id"), f.Obligatorio("service_id"), f["trip_headsign"], f["block_id"]))
            .Where(t => operador.PrefijoLineas is null || routes.ContainsKey(t.RouteId)),
            t => t.TripId);

        var stopTimes = Tabla(zip, "stop_times.txt", f => new StopTime(
                f.Obligatorio("trip_id"), int.Parse(f.Obligatorio("stop_sequence")), f.Obligatorio("stop_id"),
                Segundos(f.Obligatorio("arrival_time")), Segundos(f.Obligatorio("departure_time"))))
            .Where(p => operador.PrefijoLineas is null || trips.ContainsKey(p.TripId))
            .ToList();

        var usadas = stopTimes.Select(p => p.StopId).ToHashSet();
        var stops = PorId(Tabla(zip, "stops.txt", f => new Stop(
                f.Obligatorio("stop_id"), f["stop_name"], Decimal(f.Obligatorio("stop_lat")), Decimal(f.Obligatorio("stop_lon")), f["stop_code"]))
            .Where(s => operador.PrefijoLineas is null || usadas.Contains(s.StopId)),
            s => s.StopId);

        var fechas = Fechas(zip);
        return new Gtfs(operador, CalcularHuella(stops, routes, trips, stopTimes, fechas), stops, routes, trips, stopTimes, fechas);
    }

    /// <summary>
    /// Huella de los datos que usamos, no del archivo: la EMT genera uno nuevo cada día aunque no cambie nada,
    /// y el de Renfe cambia con cualquier tren de España.
    /// </summary>
    private static string CalcularHuella(Dictionary<string, Stop> stops, Dictionary<string, Route> routes, Dictionary<string, Trip> trips,
        List<StopTime> stopTimes, Dictionary<string, SortedSet<DateOnly>> fechas)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Anotar(params IEnumerable<object> campos) =>
            sha.AppendData(Encoding.UTF8.GetBytes(string.Join('\t', campos.Select(c => Convert.ToString(c, CultureInfo.InvariantCulture))) + "\n"));

        foreach (var s in stops.Values.OrderBy(s => s.StopId, StringComparer.Ordinal)) Anotar(s.StopId, s.StopName, s.StopLat, s.StopLon, s.StopCode);
        foreach (var r in routes.Values.OrderBy(r => r.RouteId, StringComparer.Ordinal)) Anotar(r.RouteId, r.RouteShortName, r.RouteLongName, r.RouteType, r.RouteColor);
        foreach (var t in trips.Values.OrderBy(t => t.TripId, StringComparer.Ordinal)) Anotar(t.TripId, t.RouteId, t.ServiceId, t.TripHeadsign, t.BlockId);
        foreach (var p in stopTimes.OrderBy(p => p.TripId, StringComparer.Ordinal).ThenBy(p => p.StopSequence))
            Anotar(p.TripId, p.StopSequence, p.StopId, p.ArrivalTime, p.DepartureTime);
        foreach (var servicio in trips.Values.Select(t => t.ServiceId).Distinct().Where(fechas.ContainsKey).Order(StringComparer.Ordinal))
            Anotar(fechas[servicio].Select(d => (object)d.DayNumber).Prepend(servicio));
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }

    /// <summary>Convierte "25:10:00" en 90.600. GTFS pasa de las 24 h en los servicios de madrugada.</summary>
    public static int Segundos(string hora)
    {
        var p = hora.Split(':');
        if (p.Length != 3
            || !int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out var h)
            || !int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out var m) || m > 59
            || !int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out var s) || s > 59)
            throw new InvalidDataException($"hora no válida: {hora}");
        return h * 3600 + m * 60 + s;
    }

    /// <summary>Días en que circula cada servicio: los de calendar.txt, más o menos las excepciones de calendar_dates.txt.</summary>
    private static Dictionary<string, SortedSet<DateOnly>> Fechas(ZipArchive zip)
    {
        var fechas = new Dictionary<string, SortedSet<DateOnly>>();
        SortedSet<DateOnly> De(string servicio) =>
            fechas.TryGetValue(servicio, out var f) ? f : fechas[servicio] = [];

        foreach (var (servicio, desde, hasta, circula) in Tabla(zip, "calendar.txt", f => (
                     f.Obligatorio("service_id"), Fecha(f.Obligatorio("start_date")), Fecha(f.Obligatorio("end_date")),
                     Dias.Select(d => f.Obligatorio(d) == "1").ToArray()), opcional: true))
            for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
                if (circula[(int)dia.DayOfWeek]) De(servicio).Add(dia);

        foreach (var (servicio, dia, tipo) in Tabla(zip, "calendar_dates.txt", f => (
                     f.Obligatorio("service_id"), Fecha(f.Obligatorio("date")), f.Obligatorio("exception_type")), opcional: true))
            if (tipo == "1") De(servicio).Add(dia);
            else De(servicio).Remove(dia);

        return fechas;
    }

    private static IEnumerable<T> Tabla<T>(ZipArchive zip, string nombre, Func<Fila, T> convertir, bool opcional = false)
    {
        var entrada = zip.GetEntry(nombre);
        if (entrada is null)
        {
            if (opcional) yield break;
            throw new InvalidDataException($"falta {nombre}");
        }

        using var contenido = entrada.Open();
        foreach (var valor in Csv.Leer(contenido, nombre, convertir)) yield return valor;
    }

    private static Dictionary<string, T> PorId<T>(IEnumerable<T> filas, Func<T, string> id)
    {
        var porId = new Dictionary<string, T>();
        foreach (var fila in filas)
            if (!porId.TryAdd(id(fila), fila)) throw new InvalidDataException($"{typeof(T).Name} repetido: {id(fila)}");
        return porId;
    }

    private static DateOnly Fecha(string f) => DateOnly.ParseExact(f, "yyyyMMdd", CultureInfo.InvariantCulture);

    private static double Decimal(string n) => double.Parse(n, CultureInfo.InvariantCulture);
}
