namespace YaViene.Nucleo;

public enum Etiqueta
{
    /// <summary>Predicción del operador para esta parada, respaldada por un vehículo que hemos comprobado.</summary>
    EnVivo,
    /// <summary>Calculada por nosotros a partir de datos en vivo.</summary>
    Estimado,
    SegunHorario,
    Cancelado,
}

/// <param name="Llegada">Hora programada, igual que <c>Salida</c>.</param>
public record Paso(int Orden, string Parada, DateTimeOffset Llegada, DateTimeOffset Salida);

/// <summary>Decide qué hora mostrar y cuánto fiarse. Ante la duda, la oficial: un dato en vivo falso es peor que ninguno.</summary>
public static class Verificador
{
    private static readonly TimeSpan PosicionCaduca = TimeSpan.FromMinutes(4);
    private static readonly TimeSpan Detenido = TimeSpan.FromMinutes(3);
    public static readonly TimeSpan AdelantoMaximo = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan RetrasoMaximo = TimeSpan.FromHours(2);

    /// <param name="pasos">Todos los del viaje, en orden.</param>
    /// <param name="velocidadMaxima">En metros por segundo.</param>
    public static (Etiqueta Etiqueta, DateTimeOffset Hora) Calcular(
        string viaje, ViajeEnVivo? enVivo, IReadOnlyList<Paso> pasos, Paso paso, Punto parada, double velocidadMaxima, DateTimeOffset ahora)
    {
        var oficial = (Etiqueta.SegunHorario, paso.Salida);
        if (enVivo is null) return oficial;

        // El mismo viaje se repite otros días: la cancelación es solo del que toca ahora.
        if ((enVivo.Cancelado || enVivo.Predicciones.Any(p => p.Omitida && EsDe(p, paso))) && (paso.Salida - ahora).Duration() < TimeSpan.FromHours(12))
            return (Etiqueta.Cancelado, paso.Salida);

        // Sin un vehículo visto hace poco, la predicción no la respalda nada.
        if (enVivo.Vehiculo is not { } vehiculo || (ahora - vehiculo.Hora).Duration() > PosicionCaduca) return oficial;

        // Los desvíos imposibles descartan errores del operador y también los viajes iguales de otro día.
        var desvios = pasos
            .Select(p => (Paso: p, Desvio: enVivo.Predicciones.Where(x => !x.Omitida && EsDe(x, p)).Select(x => x.Salida - p.Salida ?? x.Llegada - p.Llegada).FirstOrDefault()))
            .Where(d => d.Desvio >= -AdelantoMaximo && d.Desvio <= RetrasoMaximo)
            .Select(d => (d.Paso, Desvio: d.Desvio!.Value)).ToList();
        if (desvios.Count == 0) return oficial;

        var hora = paso.Salida + DesvioEn(paso, desvios);
        var enCurso = vehiculo.Viaje == viaje && pasos[0].Salida <= ahora;
        // La EMT ignora la espera en cabecera: un viaje que no ha empezado no puede ir adelantado.
        if (!enCurso && hora < paso.Salida) hora = paso.Salida;

        // En línea recta y a la velocidad máxima ya no llegaría a tiempo. El margen cubre el error del GPS y de la parada.
        var metros = vehiculo.Punto.MetrosHasta(parada);
        if (enCurso && hora >= ahora && metros > 500 && metros > velocidadMaxima * (hora - vehiculo.Hora).TotalSeconds) return oficial;

        // Si coincide al segundo con el horario, puede que el operador solo lo esté repitiendo.
        if (hora == paso.Salida) return oficial;

        var directa = desvios.Any(d => d.Paso == paso);
        var avanza = vehiculo.Hora - vehiculo.ParadoDesde < Detenido;
        return (directa && enCurso && avanza ? Etiqueta.EnVivo : Etiqueta.Estimado, hora);
    }

    /// <summary>Minutos, de más o de menos, que cubren al menos el 90 % de los casos medidos. <c>null</c> en las horas oficiales.</summary>
    // shortcut: medido con la EMT una tarde de festivo y hasta 20 minutos vista (decisión 007); recalcular con el histórico.
    public static int? Margen(Etiqueta etiqueta, TimeSpan antelacion) =>
        etiqueta is not (Etiqueta.EnVivo or Etiqueta.Estimado) ? null : antelacion.TotalMinutes switch
        {
            < 5 => 2,
            < 10 => 3,
            < 20 => 4,
            _ => 6,
        };

    // La EMT identifica la parada por su orden y Renfe por su código.
    private static bool EsDe(Prediccion prediccion, Paso paso) =>
        prediccion.Orden is { } orden ? orden == paso.Orden : prediccion.Parada == paso.Parada;

    /// <summary>Entre dos paradas con predicción, el desvío se reparte según el tiempo; fuera de ellas, se mantiene el de la más próxima.</summary>
    private static TimeSpan DesvioEn(Paso paso, List<(Paso Paso, TimeSpan Desvio)> desvios)
    {
        var antes = desvios.FindLast(d => d.Paso.Orden <= paso.Orden);
        var despues = desvios.Find(d => d.Paso.Orden >= paso.Orden);
        if (antes.Paso is null) return despues.Desvio;
        if (despues.Paso is null || despues.Paso.Salida == antes.Paso.Salida) return antes.Desvio;
        var parte = (paso.Salida - antes.Paso.Salida) / (despues.Paso.Salida - antes.Paso.Salida);
        return TimeSpan.FromSeconds(Math.Round((antes.Desvio + parte * (despues.Desvio - antes.Desvio)).TotalSeconds));
    }
}
