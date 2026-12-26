using System.Globalization;
using System.Net;
using System.Text.Json;
using YaViene.Nucleo;

namespace YaViene.Importador;

/// <summary>Las zonas de las paradas del Consorcio, de las que depende el precio. No están en su GTFS, pero sí en su API.</summary>
public static class Zonas
{
    private const string Api = "https://api.ctan.es/v1/Consorcios/4/";
    /// <summary>Metros hasta los que una parada sin zona toma la de la más cercana. Suele ser la del otro lado de la calle.</summary>
    private const double MuyCerca = 500;

    private record Respuesta(ParadaDeLaApi[]? Paradas, Tarifa[]? TarifasInterurbanas);
    private record ParadaDeLaApi(string IdParada, string? IdZona);
    private record Tarifa(string Saltos, string Bs);

    /// <summary>La zona de cada parada, con el identificador del GTFS. La lista general está incompleta: hay que preguntar también línea a línea.</summary>
    public static async Task<Dictionary<string, int>> Descargar(HttpClient http, IEnumerable<string> lineas)
    {
        var zonas = new Dictionary<string, int>();
        string[] rutas = ["paradas", .. lineas.Select(l => $"lineas/{l.Replace("4_", "")}/paradas")];
        // De cuatro en cuatro, para no cargar un servicio público.
        foreach (var grupo in rutas.Chunk(4))
            foreach (var r in await Task.WhenAll(grupo.Select(ruta => Pedir(http, ruta))))
                foreach (var p in r.Paradas ?? [])
                    if (Numero(p.IdZona) is > 0 and var zona) zonas[$"4_{p.IdParada}"] = zona;
        return zonas.Count > 0 ? zonas : throw new InvalidDataException("la API no da la zona de ninguna parada");
    }

    /// <summary>Unas veces las llama de la A a la E y otras del 1 al 5. Cero si no se conoce.</summary>
    public static int Numero(string? zona) => zona is [var c] ? c switch { >= '1' and <= '5' => c - '0', >= 'A' and <= 'E' => c - 'A' + 1, _ => 0 } : 0;

    /// <summary>Pone a cada parada su zona. Forma parte de la huella: si cambia, es otro horario.</summary>
    public static Horario Poner(Horario h, IReadOnlyDictionary<string, int> zonas)
    {
        var conocidas = h.Paradas.Where(p => zonas.ContainsKey(p.Id)).ToList();
        var paradas = h.Paradas.Select(p => p with { Zona = zonas.TryGetValue(p.Id, out var z) ? z : DeLaMasCercana(p) }).ToArray();
        return h with { Paradas = paradas, Huella = $"{h.Huella} {string.Concat(paradas.Select(p => p.Zona))}" };

        int DeLaMasCercana(Parada p) => conocidas.MinBy(c => c.Punto.MetrosHasta(p.Punto)) is { } c && c.Punto.MetrosHasta(p.Punto) <= MuyCerca ? zonas[c.Id] : 0;
    }

    /// <summary>Qué ha cambiado respecto a los precios escritos en <see cref="Tarifas.Interurbano"/>, o <c>null</c>.</summary>
    public static async Task<string?> CambioDeTarifas(HttpClient http)
    {
        var publicadas = ((await Pedir(http, "tarifas_interurbanas")).TarifasInterurbanas ?? [])
            .Select(t => (Saltos: int.Parse(t.Saltos), Precio: decimal.Parse(t.Bs, CultureInfo.InvariantCulture)))
            .OrderBy(t => t.Saltos).Take(Tarifas.Interurbano.Count).Select(t => t.Precio).ToList();
        return publicadas.SequenceEqual(Tarifas.Interurbano) ? null
            : $"han cambiado las tarifas: hay que revisar Tarifas.cs. Ahora son {string.Join(" / ", publicadas.Select(p => p.ToString("0.00", CultureInfo.InvariantCulture)))}";
    }

    private static async Task<Respuesta> Pedir(HttpClient http, string ruta)
    {
        for (var intento = 1; ; intento++)
        {
            try
            {
                return JsonSerializer.Deserialize<Respuesta>(await http.GetStringAsync(Api + ruta), JsonSerializerOptions.Web)!;
            }
            // Así responde a una línea de la que no tiene paradas, como la M-103.
            catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.BadRequest) { return new(null, null); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
            {
                if (intento == 3) throw new InvalidDataException($"zonas y tarifas, {ruta}: {e.Message}", e);
                await Task.Delay(TimeSpan.FromSeconds(5 * intento));
            }
        }
    }
}
