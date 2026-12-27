namespace YaViene.Nucleo;

/// <param name="Codigo">El número que se lee en el poste de la EMT, distinto del <c>Id</c>. Vacío si el operador no lo usa.</param>
/// <param name="Zona">La de tarifas del Consorcio, del 1 al 5. Cero si no se conoce o no es suya.</param>
public record Parada(string Id, string Nombre, Punto Punto, string Codigo, int Zona = 0);

/// <summary>Un paso de un recorrido, en segundos desde que el viaje sale de su primera parada.</summary>
/// <param name="Parada">Posición en <see cref="Horario.Paradas"/>.</param>
/// <param name="Orden">El <c>stop_sequence</c> de GTFS: la EMT identifica así la parada en el tiempo real.</param>
/// <param name="Subir">Los interurbanos no dejan bajar al salir de Málaga ni subir al volver: dentro de la ciudad no pueden hacer de urbanos.</param>
public record struct PasoRelativo(int Parada, int Orden, int Llegada, int Salida, bool Subir = true, bool Bajar = true);

/// <param name="Servicio">Posición en <see cref="Horario.Servicios"/>.</param>
/// <param name="Inicio">Segundos desde el inicio del día de servicio (decisión 004).</param>
public record struct Viaje(int Servicio, int Inicio);

/// <param name="Id">Con el que el operador lo nombra en el tiempo real.</param>
/// <param name="Bloque">Los viajes de un servicio con el mismo bloque los hace seguidos un mismo vehículo. Vacío si no se publica.</param>
public record struct Codigo(string Id, string Bloque);

/// <summary>Los viajes que hacen lo mismo a distinta hora. Agruparlos deja un millón de horas de paso en 0,4 MB.</summary>
public record Recorrido(string Linea, string Destino, PasoRelativo[] Pasos, Viaje[] Viajes);

/// <summary>Una publicación del horario de un operador.</summary>
/// <param name="Huella">SHA-256 de los datos: si no cambia, es el mismo horario.</param>
/// <param name="Colores">El oficial de cada línea, como «12A96A».</param>
/// <param name="Servicios">Días en que circula cada servicio.</param>
/// <param name="LeerCodigos">Los de cada viaje, por recorrido. Aparte porque son muchos y solo hacen falta con tiempo real.</param>
public record Horario(string Operador, string Huella, Parada[] Paradas, Dictionary<string, string> Colores,
    HashSet<DateOnly>[] Servicios, Recorrido[] Recorridos, Func<Codigo[][]> LeerCodigos)
{
    private readonly Lazy<Codigo[][]> codigos = new(LeerCodigos);
    private Dictionary<string, (int Servicio, string Bloque)>? porCodigo;
    private readonly Lazy<ILookup<int, (int Recorrido, int Posicion)>> pasan = new(() =>
        Recorridos.SelectMany((r, i) => r.Pasos.Select((p, j) => (p.Parada, Pasa: (i, j)))).ToLookup(x => x.Parada, x => x.Pasa));

    public DateOnly PrimerDia { get; } = Servicios.SelectMany(s => s).Min();
    public DateOnly UltimoDia { get; } = Servicios.SelectMany(s => s).Max();

    /// <summary>Por cada parada, los recorridos que pasan y en qué posición: uno circular pasa dos veces.</summary>
    public ILookup<int, (int Recorrido, int Posicion)> Pasan => pasan.Value;

    public Codigo[][] Codigos => codigos.Value;

    /// <summary>Qué servicio y bloque hace el viaje que el operador nombra así.</summary>
    public Dictionary<string, (int Servicio, string Bloque)> PorCodigo => porCodigo ??= Recorridos
        .SelectMany((r, i) => r.Viajes.Select((v, j) => (v.Servicio, Codigo: Codigos[i][j])))
        .ToDictionary(x => x.Codigo.Id, x => (x.Servicio, x.Codigo.Bloque));

    public bool Cubre(DateOnly dia) => PrimerDia <= dia && dia <= UltimoDia;

    public int ViajesEl(DateOnly dia) => Recorridos.Sum(r => r.Viajes.Count(v => Servicios[v.Servicio].Contains(dia)));
}

public static class Horarios
{
    /// <summary>Si dos cubren el mismo día, manda el último publicado.</summary>
    public static Horario? Para(this IEnumerable<Horario> horarios, string operador, DateOnly dia) =>
        horarios.LastOrDefault(h => h.Operador == operador && h.Cubre(dia));
}
