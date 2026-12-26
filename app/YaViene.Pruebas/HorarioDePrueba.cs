using YaViene.Importador;
using System.IO.Compression;

namespace YaViene.Pruebas;

internal static class HorarioDePrueba
{
    public static Dictionary<string, string> Minimo() => new()
    {
        ["routes.txt"] = "route_id,route_short_name,route_long_name,route_type\nR1,1,Centro,3",
        ["stops.txt"] = "stop_id,stop_name,stop_lat,stop_lon\n01,\"Alameda, 5\",36.72,-4.42\n02,Puerto,36.71,-4.41",
        ["trips.txt"] = "route_id,service_id,trip_id,trip_headsign\nR1,S1,V1,Puerto",
        ["stop_times.txt"] = "trip_id,arrival_time,departure_time,stop_id,stop_sequence\nV1,23:50:00,23:50:00,01,1\nV1,25:10:00,25:10:30,02,2",
        ["calendar_dates.txt"] = "service_id,date,exception_type\nS1,20261224,1",
    };

    public static Gtfs Leer(Dictionary<string, string> archivos, string? prefijo = null, bool consorcio = false)
    {
        var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (nombre, texto) in archivos)
            {
                using var w = new StreamWriter(zip.CreateEntry(nombre).Open());
                w.Write(texto);
            }
        memoria.Position = 0;
        return LectorGtfs.Leer(new Operador("prueba", prefijo, EsConsorcio: consorcio), memoria, new DateOnly(2026, 12, 26));
    }
}
