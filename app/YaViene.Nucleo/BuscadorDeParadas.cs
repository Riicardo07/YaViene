namespace YaViene.Nucleo;

/// <param name="Metros">En línea recta; <c>null</c> si no se ha indicado una ubicación.</param>
public record ParadaEncontrada(string Operador, Parada Parada, string[] Lineas, int? Metros);

public static class BuscadorDeParadas
{
    /// <summary>
    /// Paradas con ese número de poste o que contienen todas las palabras, de la más cercana a la más lejana si se indica una ubicación.
    /// </summary>
    public static IReadOnlyList<ParadaEncontrada> Buscar(IReadOnlyList<Horario> horarios, string? texto, Punto? cerca, DateOnly hoy, int cuantas = 20)
    {
        var palabras = Textos.Simple(texto ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. Vigentes(horarios, hoy)
            .SelectMany(h => h.Paradas.Select((parada, i) => (h, parada, i, Nombre: Textos.Simple(parada.Nombre))))
            // Las que no tienen pasos son estaciones y accesos del metro: ahí no para nada.
            .Where(x => (palabras is [var numero] && x.parada.Codigo == numero || palabras.All(p => x.Nombre.Contains(p, StringComparison.Ordinal))) && x.h.Pasan.Contains(x.i))
            .Select(x => (x.h, x.parada, x.i, x.Nombre, Metros: cerca?.MetrosHasta(x.parada.Punto)))
            .OrderByDescending(x => palabras is [var numero] && x.parada.Codigo == numero)
            .ThenBy(x => x.Metros)
            .ThenByDescending(x => palabras.Length > 0 && x.Nombre.StartsWith(palabras[0], StringComparison.Ordinal))
            .ThenBy(x => x.Nombre, StringComparer.Ordinal)
            .ThenBy(x => Textos.Orden(x.parada.Id))
            .Take(cuantas)
            .Select(x => Encontrada(x.h, x.i, x.Metros))];
    }

    public static ParadaEncontrada? PorId(IReadOnlyList<Horario> horarios, string operador, string id, DateOnly hoy) =>
        Vigentes(horarios, hoy).FirstOrDefault(h => h.Operador == operador) is { } h && Array.FindIndex(h.Paradas, p => p.Id == id) is >= 0 and var i
            ? Encontrada(h, i, null) : null;

    public static IEnumerable<Horario> Vigentes(IReadOnlyList<Horario> horarios, DateOnly hoy) =>
        horarios.Select(h => h.Operador).Distinct().Select(o => horarios.Para(o, hoy) ?? horarios.Last(h => h.Operador == o));

    private static ParadaEncontrada Encontrada(Horario h, int i, double? metros) => new(h.Operador, h.Paradas[i],
        [.. h.Pasan[i].Select(p => h.Recorridos[p.Recorrido].Linea).Distinct().OrderBy(Textos.Orden)],
        metros is { } m ? (int)Math.Round(m) : null);
}
