using YaViene.Importador;
using System.Net;

namespace YaViene.Pruebas;

public class DescargasTests
{
    private static readonly TimeSpan[] SinEsperar = [TimeSpan.Zero, TimeSpan.Zero];

    /// <summary>Responde lo que toque en cada intento: un zip, una página de error o un código 500.</summary>
    private class Servidor(params string[] respuestas) : HttpMessageHandler
    {
        public int Intentos;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage _, CancellationToken __)
        {
            var texto = respuestas[Intentos++];
            return Task.FromResult(new HttpResponseMessage(texto == "500" ? HttpStatusCode.InternalServerError : HttpStatusCode.OK) { Content = new StringContent(texto) });
        }
    }

    [Fact]
    public async Task Reintenta_hasta_recibir_un_zip()
    {
        var servidor = new Servidor("500", "<html>", "PK…");
        await Descargas.Descargar(new HttpClient(servidor), "http://prueba.test", SinEsperar);
        Assert.Equal(3, servidor.Intentos);
    }

    [Fact]
    public async Task Se_rinde_al_tercer_intento()
    {
        var servidor = new Servidor("500", "500", "<html>", "PK…");
        await Assert.ThrowsAsync<InvalidDataException>(() => Descargas.Descargar(new HttpClient(servidor), "http://prueba.test", SinEsperar));
        Assert.Equal(3, servidor.Intentos);
    }
}
