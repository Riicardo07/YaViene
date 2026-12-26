using YaViene.Nucleo;

namespace YaViene.Importador;

public static class Actualizador
{
    /// <summary>Agrupa en recorridos los viajes que hacen lo mismo a distinta hora.</summary>
    public static Horario Convertir(Gtfs g)
    {
        var paradas = g.Stops.Values.OrderBy(s => s.StopId, StringComparer.Ordinal).ToList();
        var numeroDeParada = paradas.Select((s, i) => (s.StopId, i)).ToDictionary(x => x.StopId, x => x.i);
        var servicios = g.Trips.Values.Select(t => t.ServiceId).Distinct().Order(StringComparer.Ordinal).ToList();
        var numeroDeServicio = servicios.Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i);

        var recorridos = g.StopTimes.GroupBy(p => p.TripId)
            .Select(pasos =>
            {
                var (viaje, orden) = (g.Trips[pasos.Key], pasos.OrderBy(p => p.StopSequence).ToList());
                var inicio = orden[0].DepartureTime;
                return (
                    Linea: g.Routes[viaje.RouteId].RouteShortName,
                    // Renfe no publica el destino.
                    Destino: viaje.TripHeadsign != "" ? viaje.TripHeadsign : g.Stops[orden[^1].StopId].StopName,
                    Pasos: orden.Select(p => new PasoRelativo(numeroDeParada[p.StopId], p.StopSequence, p.ArrivalTime - inicio, p.DepartureTime - inicio, p.PickUp, p.DropOff)).ToArray(),
                    Viaje: new Viaje(numeroDeServicio[viaje.ServiceId], inicio),
                    Codigo: new Codigo(viaje.TripId, viaje.BlockId));
            })
            .GroupBy(v => (v.Linea, v.Destino, string.Join('|', v.Pasos)))
            .Select(r => r.OrderBy(v => v.Codigo.Id, StringComparer.Ordinal).ToArray())
            .OrderBy(r => r[0].Linea, StringComparer.Ordinal).ThenBy(r => r[0].Codigo.Id, StringComparer.Ordinal).ToArray();

        return new(g.Operador.Id, g.Huella, [.. paradas.Select(s => new Parada(s.StopId, s.StopName, new(s.StopLat, s.StopLon), s.StopCode))],
            g.Routes.Values.DistinctBy(r => r.RouteShortName).ToDictionary(r => r.RouteShortName, r => r.RouteColor),
            [.. servicios.Select(s => g.FechasPorServicio[s].ToHashSet())], 
            [.. recorridos.Select(r => new Recorrido(r[0].Linea, r[0].Destino, r[0].Pasos, [.. r.Select(v => v.Viaje)]))],
            () => [.. recorridos.Select(r => r.Select(v => v.Codigo).ToArray())]);
    }

    /// <summary>
    /// Busca un día de los próximos siete en que el horario nuevo tenga menos de la mitad de viajes que el publicado.
    /// Suele ser un archivo incompleto. Se compara el mismo día para que un festivo no parezca un error.
    /// </summary>
    public static string? CambioBrusco(IEnumerable<Horario> publicados, Horario nuevo, DateOnly hoy)
    {
        foreach (var dia in Enumerable.Range(0, 7).Select(hoy.AddDays).Where(nuevo.Cubre))
            if (publicados.Para(nuevo.Operador, dia)?.ViajesEl(dia) is { } antes && nuevo.ViajesEl(dia) is var ahora && ahora < antes / 2.0)
                return $"el {dia:dd-MM-yyyy} pasaría de {antes} a {ahora} viajes";
        return null;
    }

    /// <summary>Añade el horario nuevo y quita los que ya no hacen falta: solo se conservan si cubren días, desde ayer, que el nuevo no cubre.</summary>
    public static List<Horario> Anadir(IEnumerable<Horario> publicados, Horario nuevo, DateOnly hoy)
    {
        var ayer = hoy.AddDays(-1);
        return [.. publicados.Where(h => h.Operador != nuevo.Operador
            || (nuevo.PrimerDia > ayer && h.PrimerDia < nuevo.PrimerDia && h.UltimoDia >= ayer)), nuevo];
    }
}
