namespace YaViene.Importador;

public static class Descargas
{
    // Tres intentos: a los 0, 30 y 90 segundos.
    private static readonly TimeSpan[] Esperas = [TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1)];

    public static async Task<byte[]> Descargar(HttpClient http, string url, TimeSpan[]? esperas = null)
    {
        esperas ??= Esperas;
        for (var i = 0; ; i++)
        {
            try
            {
                var bytes = await http.GetByteArrayAsync(url);
                // Todo zip empieza por «PK»; una página de error con código 200, no.
                return bytes is [(byte)'P', (byte)'K', ..] ? bytes : throw new InvalidDataException($"no es un zip ({bytes.Length} bytes)");
            }
            catch (Exception e) when (i < esperas.Length && e is HttpRequestException or TaskCanceledException or InvalidDataException)
            {
                await Task.Delay(esperas[i]);
            }
        }
    }
}
