namespace YaViene.Nucleo;

/// <summary>
/// Precio del billete sencillo, en euros, comprobado el 25-12-2026 (docs/fuentes/tarifas.md).
/// shortcut: escrito a mano; si cambia, hay que actualizarlo aquí. No incluye tarjetas, descuentos ni transbordos con tarjeta.
/// </summary>
public static class Tarifas
{
    private const decimal Emt = 1.40m, EmtAeropuerto = 4.00m, Metro = 1.35m;

    /// <summary>
    /// Lo que cuesta como poco lo que no sabemos calcular: el interurbano más barato.
    /// shortcut: el del Consorcio depende de las zonas, que no están en su GTFS; se pueden sacar de su API.
    /// </summary>
    public const decimal MinimoDesconocido = 1.60m;

    private static readonly Dictionary<string, int> ZonaDeCercanias = new()
    {
        ["54517"] = 0, ["54500"] = 0, // Centro y María Zambrano
        ["54501"] = 1, ["54412"] = 1, ["54503"] = 1, ["54505"] = 1, // Victoria Kent, Los Prados, Guadalhorce y Aeropuerto
        ["54410"] = 2, ["54408"] = 2, // Campanillas y Cártama
        ["54520"] = 2, ["54518"] = 2, ["54508"] = 2, ["54509"] = 2, ["54519"] = 2, ["54510"] = 2, // De Plaza Mayor a El Pinillo
        ["54407"] = 3, ["54406"] = 3, // Aljaima y Pizarra
        ["54511"] = 3, ["54512"] = 3, ["54513"] = 3, ["54514"] = 3, // De Benalmádena a Torreblanca
        ["54405"] = 4, ["54515"] = 4, ["54516"] = 4, // Álora, Los Boliches y Fuengirola
    };

    /// <summary><c>null</c> si falta el precio de algún tramo.</summary>
    public static decimal? Precio(IEnumerable<Tramo> tramos)
    {
        var (total, metroPagado) = (0m, false);
        var zonas = new List<int>();
        foreach (var t in tramos.Where(t => t.Operador != ""))
            switch (t.Operador)
            {
                case "emt": total += t.Linea == "A" ? EmtAeropuerto : Emt; break;
                // Se cambia de línea sin salir ni volver a pagar.
                case "metro": total += metroPagado ? 0 : Metro; metroPagado = true; break;
                case "renfe":
                    foreach (var p in t.Paradas)
                        if (ZonaDeCercanias.TryGetValue(p.Id, out var zona)) zonas.Add(zona);
                        else return null;
                    break;
                default: return null;
            }
        if (zonas.Count > 0)
            total += (zonas.Max() - zonas.Min() + 1) switch { <= 2 => 1.80m, 3 => 2.05m, 4 => 2.70m, _ => 3.60m };
        return total;
    }
}
