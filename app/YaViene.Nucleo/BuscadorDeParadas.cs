using System.Globalization;

namespace YaViene.Nucleo;

/// <param name="Metros">En línea recta; <c>null</c> si no se ha indicado una ubicación.</param>
public record ParadaEncontrada(string Operador, Parada Parada, string[] Lineas, int? Metros);

public static class BuscadorDeParadas
{
    private const int Cuantas = 20;
    private static readonly CompareInfo Comparador = CultureInfo.InvariantCulture.CompareInfo;
    private const CompareOptions SinTildes = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
    private static readonly StringComparer OrdenDeLineas = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering);

    /// <summary>Paradas que contienen todas las palabras, de la más cercana a la más lejana si se indica una ubicación.</summary>
    public static IReadOnlyList<ParadaEncontrada> Buscar(IReadOnlyList<Horario> horarios, string? texto, Punto? cerca, DateOnly hoy)
    {
        var palabras = (texto ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var vigentes = horarios.Select(h => h.Operador).Distinct().Select(o => horarios.Para(o, hoy) ?? horarios.Last(h => h.Operador == o));
        return [.. vigentes
            .SelectMany(h => h.Paradas.Select((parada, i) => (h, parada, i)))
            // Las que no tienen pasos son estaciones y accesos del metro: ahí no para nada.
            .Where(x => palabras.All(p => Comparador.IndexOf(x.parada.Nombre, p, SinTildes) >= 0) && x.h.Pasan.Contains(x.i))
            .Select(x => (x.h, x.parada, x.i, Metros: cerca?.MetrosHasta(x.parada.Punto)))
            .OrderBy(x => x.Metros)
            .ThenByDescending(x => palabras.Length > 0 && Comparador.IsPrefix(x.parada.Nombre, palabras[0], SinTildes))
            .ThenBy(x => x.parada.Nombre, StringComparer.InvariantCulture)
            .ThenBy(x => x.parada.Id, OrdenDeLineas)
            .Take(Cuantas)
            .Select(x => new ParadaEncontrada(x.h.Operador, x.parada,
                [.. x.h.Pasan[x.i].Select(p => p.Recorrido.Linea).Distinct().Order(OrdenDeLineas)],
                x.Metros is { } m ? (int)Math.Round(m) : null))];
    }
}
