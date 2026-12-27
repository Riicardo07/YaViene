using System.Text.Json;
using Microsoft.JSInterop;
using YaViene.Nucleo;

namespace YaViene.Web;

public record Sitio(string Nombre, double Lat, double Lon)
{
    public Punto Punto => new(Lat, Lon);
}

public record Favorita(string Operador, string Id);

/// <summary>Lo que la persona elige. Se guarda solo en su navegador; index.html lee de aquí el aspecto antes de arrancar.</summary>
public class Ajustes
{
    public string Modo { get; set; } = "auto";
    public string Color { get; set; } = "mar";
    public string Texto { get; set; } = "normal";
    public string Inicio { get; set; } = "";
    public List<Favorita> Favoritas { get; set; } = [];
    public Sitio? Casa { get; set; }
    public Sitio? Trabajo { get; set; }
}

public record Ubicacion(double? Lat, double? Lon, string? Error);

public record SitioEncontrado(string Nombre, string Detalle, double Lat, double Lon);

/// <summary>Lo que comparten las pantallas: horarios, tiempo real, ubicación y ajustes.</summary>
public class Estado(HttpClient http, IJSRuntime js)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Dictionary<string, (TiempoReal Fuente, DateTimeOffset Siguiente)> vivos = [];
    private IJSInProcessObjectReference? modulo;
    private Planificador? planificador;

    public Horario[]? Horarios { get; private set; }
    public bool Fallo { get; private set; }
    public Ajustes Ajustes { get; private set; } = new();
    public Punto? Yo { get; private set; }
    public string? ErrorDeUbicacion { get; private set; }

    /// <summary>Lo escrito en «Cómo ir», para no perderlo al cambiar de sección.</summary>
    public Sitio? Origen { get; set; }
    public Sitio? Destino { get; set; }

    public IJSInProcessObjectReference Js => modulo!;
    public Planificador Planificador => planificador ??= new(Horarios!);
    public static DateTimeOffset Ahora => ProximasSalidas.HoraEnMalaga(DateTimeOffset.UtcNow);
    public static DateOnly Hoy => ProximasSalidas.DiaEnMalaga(DateTimeOffset.UtcNow);

    public async Task Arrancar()
    {
        Fallo = false;
        var pedido = PedirHorarios();
        modulo ??= await js.InvokeAsync<IJSInProcessObjectReference>("import", new Uri(http.BaseAddress!, "js/app.js").ToString());
        try
        {
            if (Js.Invoke<string?>("leer") is { } guardado) Ajustes = JsonSerializer.Deserialize<Ajustes>(guardado, Json) ?? new();
        }
        catch (JsonException) { } // ajustes ilegibles: se empieza con los normales
        try { Horarios = Archivo.Leer(await pedido); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidDataException) { Fallo = true; }
    }

    /// <summary>Al superar las peticiones diarias gratuitas, Cloudflare rechaza las del puente, pero sirve sin límite los archivos publicados.</summary>
    private async Task<byte[]> PedirHorarios()
    {
        try { return await http.GetByteArrayAsync(Archivo.Nombre); }
        catch (HttpRequestException) { return await http.GetByteArrayAsync($"respaldo/{Archivo.Nombre}"); }
    }

    public void Guardar() => Js.InvokeVoid("guardar", JsonSerializer.Serialize(Ajustes, Json));

    /// <param name="pedir">Si hace falta, preguntar a la persona. Solo cuando ella lo ha pulsado.</param>
    public async Task Ubicar(bool pedir)
    {
        var u = await Js.InvokeAsync<Ubicacion>("ubicacion", pedir);
        ErrorDeUbicacion = pedir ? u.Error : null;
        if (u is { Lat: { } lat, Lon: { } lon }) Yo = new(lat, lon);
    }

    public void OlvidarError() => ErrorDeUbicacion = null;

    public bool EsFavorita(string operador, string id) => Ajustes.Favoritas.Contains(new(operador, id));

    public void CambiarFavorita(string operador, string id)
    {
        if (!Ajustes.Favoritas.Remove(new(operador, id))) Ajustes.Favoritas.Add(new(operador, id));
        Guardar();
    }

    public SalidasDeParada? Salidas(string operador, string id, int cuantas = 10)
    {
        var ahora = DateTimeOffset.UtcNow;
        return ProximasSalidas.Buscar(Horarios!, operador, id, ahora, vivos.GetValueOrDefault(operador).Fuente?.Vigente(ahora), cuantas);
    }

    /// <summary>Hay tiempo real reciente de ese operador. <c>null</c> si no lo publica.</summary>
    public bool? HayTiempoReal(string operador) =>
        TiempoReal.Publica(operador) ? vivos.GetValueOrDefault(operador).Fuente?.Vigente(DateTimeOffset.UtcNow) is not null : null;

    /// <summary>Pide el tiempo real que ya toque renovar. Se puede llamar a menudo.</summary>
    public async Task Refrescar(IEnumerable<string> operadores)
    {
        // Con la aplicación en segundo plano no se gastan datos ni peticiones.
        if (!Js.Invoke<bool>("visible")) return;
        await Task.WhenAll(operadores.Distinct().Where(TiempoReal.Publica).Select(async o =>
        {
            var (fuente, siguiente) = vivos.GetValueOrDefault(o, (new(http, o), default));
            if (DateTimeOffset.UtcNow < siguiente) return;
            vivos[o] = (fuente, DateTimeOffset.UtcNow + TiempoReal.TrasUnFallo); // mientras responde, nadie más pregunta
            var espera = await fuente.Actualizar(() => DateTimeOffset.UtcNow);
            vivos[o] = (fuente, DateTimeOffset.UtcNow + espera);
        }));
    }
}
