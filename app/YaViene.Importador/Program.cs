using YaViene.Importador;
using YaViene.Nucleo;

// Actualiza el archivo de horarios que descarga la aplicación. AVISO_HORARIOS es la dirección de Healthchecks.io
// a la que se avisa de si todo ha ido bien.
if (args is not ([_] or [_, _]))
{
    Console.Error.WriteLine("""
        Uso: dotnet run -- <archivo>             Actualiza el archivo con los horarios que publican hoy los operadores.
             dotnet run -- <archivo> <carpeta>   Igual, con los emt.zip, metro.zip y renfe.zip de la carpeta y aunque el cambio sea brusco.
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

if (Environment.GetEnvironmentVariable("AVISO_HORARIOS") is { Length: > 0 } aviso)
{
    // El correo de Healthchecks.io enlaza a este texto. Si el aviso no llega, su alarma salta igualmente.
    try { (await http.PostAsync(problemas.Count == 0 ? aviso : $"{aviso}/fail", new StringContent(string.Join('\n', problemas)))).EnsureSuccessStatusCode(); }
    catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { Console.Error.WriteLine("No se ha podido avisar a Healthchecks.io."); }
}
return problemas.Count == 0 ? 0 : 1;

async Task Actualizar(Operador operador)
{
    var bytes = carpeta is null ? await Descargas.Descargar(http, operador.Url!) : File.ReadAllBytes(Path.Combine(carpeta, $"{operador.Id}.zip"));
    var gtfs = LectorGtfs.Leer(operador, new MemoryStream(bytes));
    Console.WriteLine($"{operador.Id}: {gtfs.Routes.Count} líneas, {gtfs.Stops.Count} paradas, {gtfs.Trips.Count} viajes, {gtfs.StopTimes.Count} horas de paso");
    var (errores, avisos) = Validador.Validar(gtfs);
    foreach (var a in avisos) Console.WriteLine($"  AVISO: {a}");
    foreach (var e in errores) Problema(operador, e);
    if (errores.Count > 0) return;

    var nuevo = Actualizador.Convertir(gtfs);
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

void Problema(Operador operador, string texto)
{
    problemas.Add($"{operador.Id}: {texto}");
    Console.Error.WriteLine($"  ERROR: {problemas[^1]}");
}
