using YaViene.Nucleo.GtfsRt;

namespace YaViene.Nucleo;

public record Prediccion(int? Orden, string? Parada, DateTimeOffset? Llegada, DateTimeOffset? Salida, bool Omitida);

/// <param name="Hora">Cuándo se tomó la posición, según el propio vehículo.</param>
/// <param name="ParadoDesde">Igual que <c>Hora</c> si se está moviendo.</param>
public record Vehiculo(string Viaje, Punto Punto, DateTimeOffset Hora, DateTimeOffset ParadoDesde);

/// <param name="Vehiculo"><c>null</c> si el operador no publica dónde está, como pasa con los viajes que aún no han empezado.</param>
public record ViajeEnVivo(bool Cancelado, IReadOnlyList<Prediccion> Predicciones, Vehiculo? Vehiculo);

/// <summary>Lo último que ha publicado un operador, tal cual: quien lo use debe pasarlo por <see cref="Verificador"/>.</summary>
public record Instantanea(
    DateTimeOffset Recibida,
    IReadOnlyDictionary<string, ViajeEnVivo> Viajes,
    IReadOnlyDictionary<string, Vehiculo> Vehiculos)
{
    private const double MetrosParado = 50;

    /// <param name="mensaje">Predicciones y posiciones una detrás de otra: en protobuf, unir dos mensajes es juntar sus listas.</param>
    /// <param name="anterior">Para saber si cada vehículo se ha movido desde entonces.</param>
    public static Instantanea Leer(byte[] mensaje, Instantanea? anterior, DateTimeOffset recibida)
    {
        var entidades = FeedMessage.Parser.ParseFrom(mensaje).Entity;
        var vehiculos = new Dictionary<string, Vehiculo>();
        var porViaje = new Dictionary<string, Vehiculo>();
        foreach (var v in entidades.Select(e => e.Vehicle))
        {
            if (v?.Position is null || v.Trip is not { TripId: not "" } || !v.HasTimestamp) continue;
            var punto = new Punto(v.Position.Latitude, v.Position.Longitude);
            if (!punto.EsValido) continue;

            var id = v.Vehicle is { Id: not "" } ? v.Vehicle.Id : v.Trip.TripId;
            var hora = DateTimeOffset.FromUnixTimeSeconds((long)v.Timestamp);
            // Se compara con el sitio donde se paró, no con la última posición: así un avance muy lento también cuenta.
            var antes = anterior?.Vehiculos.GetValueOrDefault(id);
            var parado = antes is not null && antes.Punto.MetrosHasta(punto) < MetrosParado;
            vehiculos[id] = porViaje[v.Trip.TripId] = parado
                ? new(v.Trip.TripId, antes!.Punto, hora, antes.ParadoDesde)
                : new(v.Trip.TripId, punto, hora, hora);
        }

        var viajes = new Dictionary<string, ViajeEnVivo>();
        foreach (var t in entidades.Select(e => e.TripUpdate))
        {
            if (t?.Trip is not { TripId: not "" }) continue;
            viajes[t.Trip.TripId] = new(
                t.Trip.ScheduleRelationship is TripDescriptor.Types.ScheduleRelationship.Canceled or TripDescriptor.Types.ScheduleRelationship.Deleted,
                [.. t.StopTimeUpdate.Where(u => u.ScheduleRelationship != StopTimeUpdate.Types.ScheduleRelationship.NoData).Select(u => new Prediccion(
                    u.HasStopSequence ? (int)u.StopSequence : null,
                    u.HasStopId && u.StopId != "" ? u.StopId : null,
                    Hora(u.Arrival), Hora(u.Departure),
                    u.ScheduleRelationship == StopTimeUpdate.Types.ScheduleRelationship.Skipped))],
                porViaje.GetValueOrDefault(t.Trip.TripId));
        }
        return new(recibida, viajes, vehiculos);
    }

    /// <summary>La EMT, al renovar sus datos cada minuto, responde unos segundos con una lista válida pero incompleta o vacía.</summary>
    public bool EstaAMedias(Instantanea? vigente) =>
        // Todo vehículo en marcha tiene predicciones, así que sirve también para la primera respuesta.
        Viajes.Count < Vehiculos.Count / 2.0
        || (vigente is not null && (Viajes.Count < vigente.Viajes.Count / 2.0 || Vehiculos.Count < vigente.Vehiculos.Count / 2.0));

    private static DateTimeOffset? Hora(StopTimeEvent? e) =>
        e is { Time: > 0 } ? DateTimeOffset.FromUnixTimeSeconds(e.Time) : null;
}
