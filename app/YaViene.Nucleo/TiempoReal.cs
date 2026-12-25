namespace YaViene.Nucleo;

/// <summary>Pide al puente lo último que ha publicado un operador y lo conserva mientras sea reciente.</summary>
/// <param name="puente">Con la dirección del puente en <c>BaseAddress</c>.</param>
public class TiempoReal(HttpClient puente, string operador)
{
    public static readonly TimeSpan Cada = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan TrasUnFallo = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Caduca = TimeSpan.FromMinutes(2);

    private Instantanea? ultima;

    /// <summary>El Metro no publica su tiempo real.</summary>
    public static bool Publica(string operador) => operador is "emt" or "renfe";

    /// <summary><c>null</c> si lleva demasiado sin responder.</summary>
    public Instantanea? Vigente(DateTimeOffset ahora) => ultima is not null && ahora - ultima.Recibida <= Caduca ? ultima : null;

    /// <summary>Devuelve cuánto esperar hasta la siguiente vez. Si falla, se conserva lo anterior hasta que caduque.</summary>
    public async Task<TimeSpan> Actualizar(Func<DateTimeOffset> reloj)
    {
        try
        {
            var mensaje = await puente.GetByteArrayAsync($"vivo/{operador}");
            var nueva = Instantanea.Leer(mensaje, ultima, reloj());
            // Si sigue así cuando caduque la anterior, es que de verdad hay menos servicio.
            if (nueva.EstaAMedias(Vigente(reloj()))) return TrasUnFallo;
            ultima = nueva;
            return Cada;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or Google.Protobuf.InvalidProtocolBufferException)
        {
            return TrasUnFallo;
        }
    }
}
