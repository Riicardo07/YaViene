namespace YaViene.Nucleo;

public record Parada(string Id, string Nombre, Punto Punto);

/// <summary>Un paso de un recorrido, en segundos desde que el viaje sale de su primera parada.</summary>
/// <param name="Parada">Posición en <see cref="Horario.Paradas"/>.</param>
/// <param name="Orden">El <c>stop_sequence</c> de GTFS: la EMT identifica así la parada en el tiempo real.</param>
public record struct PasoRelativo(int Parada, int Orden, int Llegada, int Salida);

/// <param name="Servicio">Posición en <see cref="Horario.Servicios"/>.</param>
/// <param name="Inicio">Segundos desde el inicio del día de servicio (decisión 004).</param>
/// <param name="Bloque">Los viajes de un servicio con el mismo bloque los hace seguidos un mismo vehículo. Vacío si no se publica.</param>
public record Viaje(string Id, int Servicio, int Inicio, string Bloque);

/// <summary>Los viajes que hacen lo mismo a distinta hora. Agruparlos deja un millón de horas de paso en 0,3 MB.</summary>
public record Recorrido(string Linea, string Destino, PasoRelativo[] Pasos, Viaje[] Viajes);

/// <summary>Una publicación del horario de un operador.</summary>
/// <param name="Huella">SHA-256 de los datos: si no cambia, es el mismo horario.</param>
/// <param name="Servicios">Días en que circula cada servicio.</param>
public record Horario(string Operador, string Huella, Parada[] Paradas, HashSet<DateOnly>[] Servicios, Recorrido[] Recorridos)
{
    public DateOnly PrimerDia { get; } = Servicios.SelectMany(s => s).Min();
    public DateOnly UltimoDia { get; } = Servicios.SelectMany(s => s).Max();

    /// <summary>Por cada parada, los recorridos que pasan y en qué posición: uno circular pasa dos veces.</summary>
    public ILookup<int, (Recorrido Recorrido, int Posicion)> Pasan { get; } =
        Recorridos.SelectMany(r => r.Pasos.Select((p, i) => (p.Parada, Pasa: (r, i)))).ToLookup(x => x.Parada, x => x.Pasa);

    public Dictionary<string, Viaje> Viajes { get; } = Recorridos.SelectMany(r => r.Viajes).ToDictionary(v => v.Id);

    public bool Cubre(DateOnly dia) => PrimerDia <= dia && dia <= UltimoDia;

    public int ViajesEl(DateOnly dia) => Viajes.Values.Count(v => Servicios[v.Servicio].Contains(dia));
}

public static class Horarios
{
    /// <summary>Si dos cubren el mismo día, manda el último publicado.</summary>
    public static Horario? Para(this IEnumerable<Horario> horarios, string operador, DateOnly dia) =>
        horarios.LastOrDefault(h => h.Operador == operador && h.Cubre(dia));
}
