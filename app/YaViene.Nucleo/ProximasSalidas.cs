namespace YaViene.Nucleo;

/// <param name="Hora">La que hay que enseñar, con la fecha real en Málaga: las 24:30 del viernes son aquí las 00:30 del sábado.</param>
/// <param name="Programada">La oficial. La diferencia con <c>Hora</c> es el retraso o el adelanto.</param>
/// <param name="Margen">Minutos que puede adelantarse o retrasarse respecto a <c>Hora</c>; <c>null</c> si es la oficial, porque no sabemos cuánto falla.</param>
public record Salida(string Linea, string Destino, DateTimeOffset Hora, DateTimeOffset Programada, Etiqueta Etiqueta, int? Margen);

/// <param name="HorarioVigente"><c>false</c> si no hay horario para hoy: una lista vacía no significa entonces que no pase nada.</param>
public record SalidasDeParada(string Nombre, bool HorarioVigente, IReadOnlyList<Salida> Salidas);

public static class ProximasSalidas
{
    private const int Cuantas = 10;
    /// <summary>Las predicciones cambian cada minuto: uno que «debía» pasar hace unos segundos puede estar llegando.</summary>
    private static readonly TimeSpan Margen = TimeSpan.FromMinutes(1);
    private static readonly TimeZoneInfo Malaga = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    /// <summary>En metros por segundo; solo sirve para descartar lo imposible.</summary>
    private static double VelocidadMaxima(string operador) => operador == "emt" ? 25 : 45;

    public static DateOnly DiaEnMalaga(DateTimeOffset momento) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(momento, Malaga).DateTime);

    /// <summary>Devuelve <c>null</c> si la parada no existe.</summary>
    public static SalidasDeParada? Buscar(IReadOnlyList<Horario> horarios, string operador, string parada, DateTimeOffset ahora, Instantanea? enVivo = null)
    {
        var nombre = horarios.Where(h => h.Operador == operador).SelectMany(h => h.Paradas).LastOrDefault(p => p.Id == parada)?.Nombre;
        if (nombre is null) return null;

        var hoy = DiaEnMalaga(ahora);
        // Ayer, por los viajes que siguen de madrugada (24:30); mañana, para que de noche salgan los primeros del día siguiente.
        var salidas = new[] { hoy.AddDays(-1), hoy, hoy.AddDays(1) }
            .SelectMany(dia => horarios.Para(operador, dia) is { } h ? DelDia(h, parada, dia, ahora, enVivo) : []);
        return new(nombre, horarios.Para(operador, hoy) is not null, [.. salidas.OrderBy(s => s.Hora).Take(Cuantas)]);
    }

    private static IEnumerable<Salida> DelDia(Horario h, string idParada, DateOnly dia, DateTimeOffset ahora, Instantanea? enVivo)
    {
        var parada = Array.FindIndex(h.Paradas, p => p.Id == idParada);
        var inicio = InicioDelServicio(dia);
        // Un viaje retrasado aún puede estar por llegar aunque su hora oficial ya haya pasado.
        var desde = ahora - Verificador.RetrasoMaximo - Margen;

        // El operador no dice qué vehículo hará un viaje que no ha empezado, pero el horario sí: el que ahora hace otro de su bloque.
        var bloques = (enVivo?.Vehiculos.Values ?? [])
            .Select(v => (Vehiculo: v, Viaje: h.Viajes.GetValueOrDefault(v.Viaje)))
            .Where(x => x.Viaje is { Bloque: not "" })
            .ToLookup(x => (x.Viaje!.Servicio, x.Viaje.Bloque), x => x.Vehiculo);

        return h.Pasan[parada]
            // En la última parada del viaje no se puede subir.
            .Where(x => x.Posicion < x.Recorrido.Pasos.Length - 1)
            .SelectMany(x => x.Recorrido.Viajes.Select(v => (x.Recorrido, x.Posicion, Viaje: v, Programada: inicio.AddSeconds(v.Inicio + x.Recorrido.Pasos[x.Posicion].Salida))))
            .Where(c => h.Servicios[c.Viaje.Servicio].Contains(dia) && c.Programada >= desde)
            .OrderBy(c => c.Programada)
            .Select(c =>
            {
                var publicado = enVivo?.Viajes.GetValueOrDefault(c.Viaje.Id);
                if (publicado is null) return (c, Etiqueta: Etiqueta.SegunHorario, Hora: c.Programada);
                if (publicado.Vehiculo is null) publicado = publicado with { Vehiculo = bloques[(c.Viaje.Servicio, c.Viaje.Bloque)].FirstOrDefault() };
                var sale = inicio.AddSeconds(c.Viaje.Inicio);
                var pasos = c.Recorrido.Pasos.Select(p => new Paso(p.Orden, h.Paradas[p.Parada].Id, sale.AddSeconds(p.Llegada), sale.AddSeconds(p.Salida))).ToList();
                var r = Verificador.Calcular(c.Viaje.Id, publicado, pasos, pasos[c.Posicion], h.Paradas[parada].Punto, VelocidadMaxima(h.Operador), ahora);
                return (c, r.Etiqueta, r.Hora);
            })
            .Where(r => r.Hora >= (r.Etiqueta is Etiqueta.EnVivo or Etiqueta.Estimado ? ahora - Margen : ahora))
            // Uno que se adelanta 15 minutos puede colarse por delante de los diez primeros.
            .TakeWhile((r, i) => i < Cuantas || r.c.Programada <= ahora + Verificador.AdelantoMaximo + TimeSpan.FromHours(1))
            .Select(r => new Salida(r.c.Recorrido.Linea, r.c.Recorrido.Destino,
                TimeZoneInfo.ConvertTime(r.Hora, Malaga), TimeZoneInfo.ConvertTime(r.c.Programada, Malaga), r.Etiqueta, Verificador.Margen(r.Etiqueta, r.Hora - ahora)));
    }

    /// <summary>GTFS cuenta desde «mediodía menos 12 horas», no desde medianoche: solo se distinguen los días de cambio de hora.</summary>
    private static DateTimeOffset InicioDelServicio(DateOnly dia)
    {
        var mediodia = dia.ToDateTime(new TimeOnly(12, 0));
        return new DateTimeOffset(mediodia, Malaga.GetUtcOffset(mediodia)).AddHours(-12);
    }
}
