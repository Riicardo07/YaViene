namespace YaViene.Importador;

/// <summary>
/// El Consorcio añade en los festivos el servicio especial sin quitar el ordinario, y solo publica los festivos del año en curso.
/// Tal cual, saldrían buses que no existen (decisión 011).
/// </summary>
public static class Festivos
{
    /// <summary>Los de toda Andalucía. shortcut: faltan los dos locales de cada municipio; añadirlos si se encuentran líneas que cambian ese día.</summary>
    public static HashSet<DateOnly> EnAndalucia(int ano)
    {
        var pascua = Pascua(ano);
        return [pascua.AddDays(-3), pascua.AddDays(-2), .. new[] { (1, 1), (1, 6), (2, 28), (5, 1), (8, 15), (10, 12), (11, 1), (12, 6), (12, 8), (12, 25) }
            .Select(f => new DateOnly(ano, f.Item1, f.Item2))
            // El que cae en domingo pasa al lunes; el domingo ya tiene servicio de domingo.
            .Select(d => d.DayOfWeek == DayOfWeek.Sunday ? d.AddDays(1) : d)];
    }

    /// <summary>
    /// Deja en cada día solo los servicios que circulan, línea a línea: si hay uno hecho para esa fecha, ese;
    /// si es festivo, el que el Consorcio ha añadido ese día o, si no hay, el de los domingos. Una línea sin ninguno no circula.
    /// </summary>
    /// <param name="anadidas">Los días de <paramref name="fechas"/> que son excepciones y no parte de la semana normal.</param>
    /// <param name="hoy">Se conserva desde el mes anterior y durante seis meses: los calendarios llegan a 2030.</param>
    public static Dictionary<string, SortedSet<DateOnly>> Corregir(Dictionary<string, SortedSet<DateOnly>> fechas,
        HashSet<(string Servicio, DateOnly Dia)> anadidas, IEnumerable<IEnumerable<string>> serviciosPorLinea, DateOnly hoy)
    {
        // Límites que solo cambian una vez al mes, para no dar por nuevo cada día el mismo horario.
        var desde = new DateOnly(hoy.Year, hoy.Month, 1).AddMonths(-1);
        var hasta = desde.AddMonths(7);
        var festivos = Enumerable.Range(desde.Year, hasta.Year - desde.Year + 1).SelectMany(EnAndalucia).ToHashSet();
        var corregidas = new Dictionary<string, SortedSet<DateOnly>>();

        foreach (var linea in serviciosPorLinea)
        {
            var servicios = linea.Where(fechas.ContainsKey).ToList();
            for (var dia = desde; dia < hasta; dia = dia.AddDays(1))
                foreach (var s in DelDia(servicios, dia))
                {
                    if (!corregidas.TryGetValue(s, out var dias)) corregidas[s] = dias = [];
                    dias.Add(dia);
                }
        }
        return corregidas;

        List<string> DelDia(List<string> servicios, DateOnly dia)
        {
            var normales = servicios.Where(s => fechas[s].Contains(dia)).ToList();
            var soloEseDia = normales.Where(s => fechas[s].Count == 1).ToList();
            if (soloEseDia.Count > 0) return soloEseDia;
            if (!festivos.Contains(dia)) return normales;

            var domingo = dia.AddDays((7 - (int)dia.DayOfWeek) % 7);
            var deDomingo = servicios.Where(s => fechas[s].Count > 1 && fechas[s].Contains(domingo)).ToList();
            var especiales = normales.Where(s => anadidas.Contains((s, dia))).ToList();
            return especiales.Count == 0 ? deDomingo : [.. especiales.Union(normales.Intersect(deDomingo))];
        }
    }

    /// <summary>Domingo de Pascua (algoritmo de Meeus, Jones y Butcher).</summary>
    private static DateOnly Pascua(int ano)
    {
        var (a, b, c) = (ano % 19, ano / 100, ano % 100);
        var h = (19 * a + b - b / 4 - (b - (b + 8) / 25 + 1) / 3 + 15) % 30;
        var l = (32 + 2 * (b % 4) + 2 * (c / 4) - h - c % 4) % 7;
        var n = h + l - 7 * ((a + 11 * h + 22 * l) / 451) + 114;
        return new(ano, n / 31, n % 31 + 1);
    }
}
