using System.Net;
using Google.Protobuf;
using YaViene.Nucleo;
using YaViene.Nucleo.GtfsRt;

namespace YaViene.Pruebas;

public class TiempoRealTests
{
    private static readonly DateTimeOffset Inicio = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private class Puente : HttpMessageHandler
    {
        public HttpContent? Responde;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage p, CancellationToken _) =>
            Task.FromResult(new HttpResponseMessage(Responde is null ? HttpStatusCode.BadGateway : HttpStatusCode.OK) { Content = Responde });
    }

    [Fact]
    public async Task Si_el_puente_falla_conserva_lo_ultimo_hasta_que_caduca()
    {
        var puente = new Puente { Responde = new ByteArrayContent(new FeedMessage { Entity = { new FeedEntity { TripUpdate = new() { Trip = new() { TripId = "V1" } } } } }.ToByteArray()) };
        var enVivo = new TiempoReal(new(puente) { BaseAddress = new("http://prueba.test/") }, "emt");

        Assert.Equal(TiempoReal.Cada, await enVivo.Actualizar(() => Inicio));
        foreach (var malo in new HttpContent?[] { null, new StringContent("<html>"), new ByteArrayContent([]) })
        {
            puente.Responde = malo;
            Assert.Equal(TiempoReal.TrasUnFallo, await enVivo.Actualizar(() => Inicio.AddMinutes(1)));
        }

        Assert.Contains("V1", enVivo.Vigente(Inicio.AddMinutes(2))!.Viajes.Keys);
        Assert.Null(enVivo.Vigente(Inicio.AddMinutes(3)));
    }
}
