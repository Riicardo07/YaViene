namespace YaViene.Nucleo;

/// <param name="Color">El oficial de la línea, como «12A96A».</param>
/// <param name="Hora">La que hay que enseñar, con la fecha real en Málaga: las 24:30 del viernes son aquí las 00:30 del sábado.</param>
/// <param name="Programada">La oficial. La diferencia con <c>Hora</c> es el retraso o el adelanto.</param>
/// <param name="Margen">Minutos que puede adelantarse o retrasarse respecto a <c>Hora</c>; <c>null</c> si es la oficial, porque no sabemos cuánto falla.</param>
public record Salida(string Linea, string Color, string Destino, DateTimeOffset Hora, DateTimeOffset Programada, Etiqueta Etiqueta, int? Margen);

/// <param name="HorarioVigente"><c>false</c> si no hay horario para hoy: una lista vacía no significa entonces que no pase nada.</param>
/// <param name="SoloBajada">Pasan vehículos, pero en ninguno se puede subir aquí.</param>
public record SalidasDeParada(string Nombre, bool HorarioVigente, bool SoloBajada, IReadOnlyList<Salida> Salidas);

public static class ProximasSalidas
{
    /// <summary>Las predicciones cambian cada minuto: uno que «debía» pasar hace unos segundos puede estar llegando.</summary>
    private static readonly TimeSpan Margen = TimeSpan.FromMinutes(1);
    private static readonly TimeZoneInfo Malaga = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    /// <summary>En metros por segundo; solo sirve para descartar lo imposible.</summary>
    private static double VelocidadMaxima(string operador) => operador == "emt" ? 25 : 45;

    public static DateTimeOffset HoraEnMalaga(DateTimeOffset momento) => TimeZoneInfo.ConvertTime(momento, Malaga);

    /// <summary>La que marca un reloj de Málaga.</summary>
    public static DateTimeOffset HoraEnMalaga(DateTime reloj) => new(reloj, Malaga.GetUtcOffset(reloj));

    public static DateOnly DiaEnMalaga(DateTimeOffset momento) => DateOnly.FromDateTime(HoraEnMalaga(momento).DateTime);

    /// <summary>Devuelve <c>null</c> si la parada no existe.</summary>
    public static SalidasDeParada? Buscar(IReadOnlyList<Horario> horarios, string operador, string parada, DateTimeOffset ahora, Instantanea? enVivo = null, int cuantas = 10)
    {
        var nombre = horarios.Where(h => h.Operador == operador).SelectMany(h => h.Paradas).LastOrDefault(p => p.Id == parada)?.Nombre;
        if (nombre is null) return null;

        var hoy = DiaEnMalaga(ahora);
        // Ayer, por los viajes que siguen de madrugada (24:30); mañana, para que de noche salgan los primeros del día siguiente.
        var salidas = new[] { hoy.AddDays(-1), hoy, hoy.AddDays(1) }
            .SelectMany(dia => horarios.Para(operador, dia) is { } h ? DelDia(h, parada, dia, ahora, enVivo, cuantas) : []);
        var deHoy = horarios.Para(operador, hoy);
        var soloBajada = deHoy is not null && Array.FindIndex(deHoy.Paradas, p => p.Id == parada) is >= 0 and var i && !deHoy.Pasan[i].Any(x => SePuedeSubir(deHoy, x));
        return new(nombre, deHoy is not null, soloBajada, [.. salidas.OrderBy(s => s.Hora).Take(cuantas)]);
    }

    /// <summary>En la última parada del viaje no se puede, y hay otras que el operador reserva para bajar.</summary>
    private static bool SePuedeSubir(Horario h, (int Recorrido, int Posicion) x) =>
        h.Recorridos[x.Recorrido].Pasos is var pasos && x.Posicion < pasos.Length - 1 && pasos[x.Posicion].Subir;

    private static IEnumerable<Salida> DelDia(Horario h, string idParada, DateOnly dia, DateTimeOffset ahora, Instantanea? enVivo, int cuantas)
    {
        var parada = Array.FindIndex(h.Paradas, p => p.Id == idParada);
        var inicio = InicioDelServicio(dia);
        // Un viaje retrasado aún puede estar por llegar aunque su hora oficial ya haya pasado.
        var desde = ahora - Verificador.RetrasoMaximo - Margen;

        // El operador no dice qué vehículo hará un viaje que no ha empezado, pero el horario sí: el que ahora hace otro de su bloque.
        var bloques = (enVivo?.Vehiculos.Values ?? [])
            .Select(v => (Vehiculo: v, Conocido: h.PorCodigo.TryGetValue(v.Viaje, out var viaje), Viaje: viaje))
            .Where(x => x.Conocido && x.Viaje.Bloque != "")
            .ToLookup(x => x.Viaje, x => x.Vehiculo);

        return h.Pasan[parada]
            .Where(x => SePuedeSubir(h, x))
            .SelectMany(x => h.Recorridos[x.Recorrido].Viajes.Select((v, i) => (Recorrido: h.Recorridos[x.Recorrido], x.Posicion, Viaje: v, Numero: (x.Recorrido, i), Programada: inicio.AddSeconds(v.Inicio + h.Recorridos[x.Recorrido].Pasos[x.Posicion].Salida))))
            .Where(c => h.Servicios[c.Viaje.Servicio].Contains(dia) && c.Programada >= desde)
            .OrderBy(c => c.Programada)
            .Select(c =>
            {
                var codigo = enVivo is null ? default : h.Codigos[c.Numero.Recorrido][c.Numero.i];
                if (enVivo?.Viajes.GetValueOrDefault(codigo.Id) is not { } publicado) return (c, Etiqueta: Etiqueta.SegunHorario, Hora: c.Programada);
                if (publicado.Vehiculo is null) publicado = publicado with { Vehiculo = bloques[(c.Viaje.Servicio, codigo.Bloque)].FirstOrDefault() };
                var sale = inicio.AddSeconds(c.Viaje.Inicio);
                var pasos = c.Recorrido.Pasos.Select(p => new Paso(p.Orden, h.Paradas[p.Parada].Id, sale.AddSeconds(p.Llegada), sale.AddSeconds(p.Salida))).ToList();
                var r = Verificador.Calcular(codigo.Id, publicado, pasos, pasos[c.Posicion], h.Paradas[parada].Punto, VelocidadMaxima(h.Operador), ahora);
                return (c, r.Etiqueta, r.Hora);
            })
            .Where(r => r.Hora >= (r.Etiqueta is Etiqueta.EnVivo or Etiqueta.Estimado ? ahora - Margen : ahora))
            // Uno que se adelanta 15 minutos puede colarse por delante de los diez primeros.
            .TakeWhile((r, i) => i < cuantas || r.c.Programada <= ahora + Verificador.AdelantoMaximo + TimeSpan.FromHours(1))
            .Select(r => new Salida(r.c.Recorrido.Linea, h.Colores.GetValueOrDefault(r.c.Recorrido.Linea, ""), r.c.Recorrido.Destino,
                TimeZoneInfo.ConvertTime(r.Hora, Malaga), TimeZoneInfo.ConvertTime(r.c.Programada, Malaga), r.Etiqueta, Verificador.Margen(r.Etiqueta, r.Hora - ahora)));
    }

    /// <summary>GTFS cuenta desde «mediodía menos 12 horas», no desde medianoche: solo se distinguen los días de cambio de hora.</summary>
    internal static DateTimeOffset InicioDelServicio(DateOnly dia)
    {
        var mediodia = dia.ToDateTime(new TimeOnly(12, 0));
        return new DateTimeOffset(mediodia, Malaga.GetUtcOffset(mediodia)).AddHours(-12);
    }
}
