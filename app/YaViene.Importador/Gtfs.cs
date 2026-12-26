namespace YaViene.Importador;

// Los nombres de campos son los de GTFS: https://gtfs.org/documentation/schedule/reference/
public record Stop(string StopId, string StopName, double StopLat, double StopLon, string StopCode);

public record Route(string RouteId, string RouteShortName, string RouteLongName, int RouteType, string RouteColor);

public record Trip(string TripId, string RouteId, string ServiceId, string TripHeadsign, string BlockId);

/// <summary>Las horas son segundos desde el inicio del día de servicio: las 25:10:00 son 90.600.</summary>
public record StopTime(string TripId, int StopSequence, string StopId, int ArrivalTime, int DepartureTime, bool PickUp = true, bool DropOff = true);

/// <param name="PrefijoLineas">Si se indica, solo se importan las líneas que empiezan así.</param>
/// <param name="Url">Dónde publica su horario.</param>
/// <param name="EsConsorcio">Su GTFS tiene errores conocidos que hay que corregir (docs/fuentes/consorcio.md).</param>
public record Operador(string Id, string? PrefijoLineas = null, string? Url = null, bool EsConsorcio = false);

/// <summary>El horario de un operador tal como lo publica. <c>Huella</c> es la de sus datos, no la del archivo.</summary>
public record Gtfs(
    Operador Operador,
    string Huella,
    IReadOnlyDictionary<string, Stop> Stops,
    IReadOnlyDictionary<string, Route> Routes,
    IReadOnlyDictionary<string, Trip> Trips,
    IReadOnlyList<StopTime> StopTimes,
    IReadOnlyDictionary<string, SortedSet<DateOnly>> FechasPorServicio);
