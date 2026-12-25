namespace YaViene.Importador;

/// <param name="Errores">Harían mostrar información falsa: el horario no se puede usar.</param>
/// <param name="Avisos">Falta información, pero la que hay es correcta.</param>
public record Validacion(List<string> Errores, List<string> Avisos);

public static class Validador
{
    public static Validacion Validar(Gtfs h)
    {
        List<string> errores = [], avisos = [];
        void Anotar(List<string> donde, string problema, IEnumerable<string> casos)
        {
            var lista = casos.ToList();
            if (lista.Count > 0) donde.Add($"{problema}: {lista.Count} (por ejemplo, {lista[0]})");
        }

        if (h.StopTimes.Count == 0) errores.Add("no hay ninguna hora de paso");

        var pasos = h.StopTimes.ToLookup(p => p.TripId);
        Anotar(errores, "viajes de una línea que no existe", h.Trips.Values.Where(t => !h.Routes.ContainsKey(t.RouteId)).Select(t => t.TripId));
        Anotar(errores, "viajes que no circulan ningún día",
            h.Trips.Values.Where(t => !h.FechasPorServicio.TryGetValue(t.ServiceId, out var f) || f.Count == 0).Select(t => t.TripId));
        // Renfe publica así dos trenes diarios de la C2: no se pueden mostrar, pero el resto es válido.
        Anotar(avisos, "viajes sin horas de paso", h.Trips.Keys.Where(id => !pasos.Contains(id)));
        Anotar(errores, "horas de paso de un viaje que no existe", pasos.Where(p => !h.Trips.ContainsKey(p.Key)).Select(p => p.Key));
        Anotar(errores, "horas de paso en una parada que no existe",
            h.StopTimes.Where(p => !h.Stops.ContainsKey(p.StopId)).Select(p => p.StopId));
        Anotar(errores, "viajes que retroceden en el tiempo", pasos.Where(Retrocede).Select(p => p.Key));
        Anotar(errores, "paradas fuera de la provincia de Málaga",
            h.Stops.Values.Where(s => s.StopLat is < 36.2 or > 37.4 || s.StopLon is < -5.7 or > -3.7).Select(s => s.StopId));
        return new Validacion(errores, avisos);
    }

    private static bool Retrocede(IEnumerable<StopTime> viaje)
    {
        var anterior = int.MinValue;
        foreach (var p in viaje.OrderBy(p => p.StopSequence))
        {
            if (p.ArrivalTime < anterior || p.DepartureTime < p.ArrivalTime) return true;
            anterior = p.DepartureTime;
        }
        return false;
    }
}
