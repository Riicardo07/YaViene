using YaViene.Importador;
using YaViene.Nucleo;

// Actualiza el archivo de horarios que descarga la aplicación. Acaba con 1 si algún operador ha fallado o su horario caduca pronto.
if (args is not ([_] or [_, _]))
{
    Console.Error.WriteLine("""
        Uso: dotnet run -- <archivo>             Actualiza el archivo con los horarios que publican hoy los operadores.
             dotnet run -- <archivo> <carpeta>   Igual, con los zip de la carpeta (emt.zip, metro.zip, renfe.zip y consorcio.zip) y aunque el cambio sea brusco.
        """);
    return 2;
}
var (destino, carpeta) = (args[0], args.ElementAtOrDefault(1));

Console.OutputEncoding = System.Text.Encoding.UTF8;
Operador[] operadores =
[
    new("emt", Url: "https://datosabiertos.malaga.eu/recursos/transporte/EMT/lineasYHorarios/google_transit_txt.zip"),
    new("metro", Url: "https://metromalaga.es/GTFS/GTFS_METRO_MALAGA.zip"),
    new("renfe", PrefijoLineas: "32T", Url: "https://ssl.renfe.com/ftransit/Fichero_CER_FOMENTO/fomento_transit.zip"),
    // El de los nueve consorcios andaluces: el 4 es el de Málaga.
    new("consorcio", PrefijoLineas: "4_", Url: "https://api.ctan.es/v1/datos/UNIFICADO/gtfs.zip", EsConsorcio: true),
];
var hoy = ProximasSalidas.DiaEnMalaga(DateTimeOffset.UtcNow);
var problemas = new List<string>();
using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
// La EMT y el Metro responden 403 a los programas que no se identifican.
http.DefaultRequestHeaders.UserAgent.ParseAdd("gtfs-importer/1.0");

List<Horario> horarios = File.Exists(destino) ? [.. Archivo.Leer(File.ReadAllBytes(destino))] : [];
var cambia = false;
foreach (var operador in operadores)
{
    try { await Actualizar(operador); }
    // Un operador que falla no impide actualizar los demás, y conserva el horario que ya tenía.
    catch (Exception e) when (e is IOException or InvalidDataException or HttpRequestException or TaskCanceledException)
    {
        Problema(operador, e.Message);
    }
}
if (cambia) File.WriteAllBytes(destino, Archivo.Escribir(horarios));
Console.WriteLine(cambia ? $"{destino}: {new FileInfo(destino).Length / 1024} KB" : "Sin cambios.");

return problemas.Count == 0 ? 0 : 1;

async Task Actualizar(Operador operador)
{
    var bytes = carpeta is null ? await Descargas.Descargar(http, operador.Url!) : File.ReadAllBytes(Path.Combine(carpeta, $"{operador.Id}.zip"));
    var gtfs = LectorGtfs.Leer(operador, new MemoryStream(bytes), hoy);
    Console.WriteLine($"{operador.Id}: {gtfs.Routes.Count} líneas, {gtfs.Stops.Count} paradas, {gtfs.Trips.Count} viajes, {gtfs.StopTimes.Count} horas de paso");
    var (errores, avisos) = Validador.Validar(gtfs);
    foreach (var a in avisos) Console.WriteLine($"  AVISO: {a}");
    foreach (var e in errores) Problema(operador, e);
    if (errores.Count > 0) return;

    var nuevo = Actualizador.Convertir(gtfs);
    if (operador.EsConsorcio) nuevo = await ConZonas(operador, nuevo, gtfs.Routes.Keys);
    Console.WriteLine($"  del {nuevo.PrimerDia:dd-MM-yyyy} al {nuevo.UltimoDia:dd-MM-yyyy}");
    if (nuevo.UltimoDia < hoy.AddDays(7)) Problema(operador, $"el horario publicado acaba el {nuevo.UltimoDia:dd-MM-yyyy}");
    if (horarios.LastOrDefault(h => h.Operador == operador.Id)?.Huella == nuevo.Huella) return;
    // Con una carpeta se acepta: quien la indica ya ha comprobado que el cambio es verdadero.
    if (carpeta is null && Actualizador.CambioBrusco(horarios, nuevo, hoy) is { } brusco)
    {
        Problema(operador, brusco);
        return;
    }
    horarios = Actualizador.Anadir(horarios, nuevo, hoy);
    cambia = true;
    Console.WriteLine("  Horario nuevo.");
}

async Task<Horario> ConZonas(Operador operador, Horario nuevo, IEnumerable<string> lineas)
{
    Dictionary<string, int> zonas;
    try
    {
        zonas = await Zonas.Descargar(http, lineas);
        if (await Zonas.CambioDeTarifas(http) is { } cambio) Problema(operador, cambio);
    }
    // Sin la API hay horario igual, con las zonas del que ya estaba publicado.
    catch (InvalidDataException e)
    {
        Problema(operador, e.Message);
        zonas = horarios.LastOrDefault(h => h.Operador == operador.Id)?.Paradas.Where(p => p.Zona > 0).ToDictionary(p => p.Id, p => p.Zona) ?? [];
    }
    nuevo = Zonas.Poner(nuevo, zonas);
    Console.WriteLine($"  {nuevo.Paradas.Count(p => p.Zona > 0)} paradas con zona");
    return nuevo;
}

void Problema(Operador operador, string texto)
{
    problemas.Add($"{operador.Id}: {texto}");
    Console.Error.WriteLine($"  ERROR: {problemas[^1]}");
}
