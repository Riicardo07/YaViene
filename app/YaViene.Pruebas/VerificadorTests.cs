using YaViene.Nucleo;

namespace YaViene.Pruebas;

/// <summary>Un viaje con pasos a las 10:00, 10:10, 10:20 y 10:30. Se mira la parada de las 10:20, a 1.112 m del bus.</summary>
public class VerificadorTests
{
    private static readonly DateTimeOffset Diez = DateTimeOffset.Parse("2027-01-08T10:00:00+01:00");
    private static readonly Punto Parada = new(36.72, -4.42);
    private static readonly Paso[] Pasos = [.. Enumerable.Range(0, 4).Select(i => new Paso(i + 1, $"P{i + 1}", Min(i * 10), Min(i * 10)))];

    private static DateTimeOffset Min(double minutos) => Diez.AddMinutes(minutos);
    private static Prediccion En(int orden, double minuto) => new(orden, null, Min(minuto), null, false);

    /// <param name="antiguedad">Minutos desde la última posición.</param>
    /// <param name="parado">Minutos que lleva sin moverse.</param>
    private static string Ver(Prediccion[] predicciones, double ahora = 12, double antiguedad = 1, double parado = 0,
        string viajeDelBus = "V", double lat = 36.71, bool cancelado = false, bool sinBus = false)
    {
        var hora = Min(ahora - antiguedad);
        var bus = sinBus ? null : new Vehiculo(viajeDelBus, new(lat, -4.42), hora, hora.AddMinutes(-parado));
        var r = Verificador.Calcular("V", new(cancelado, predicciones, bus), Pasos, Pasos[2], Parada, 25, Min(ahora));
        return $"{r.Etiqueta} {r.Hora:HH:mm:ss}";
    }

    [Fact]
    public void Una_prediccion_respaldada_por_el_bus_es_en_vivo() => Assert.Equal("EnVivo 10:23:00", Ver([En(3, 23)]));

    [Fact]
    public void Renfe_identifica_la_parada_por_su_codigo() =>
        Assert.Equal("EnVivo 10:23:00", Ver([new(null, "P3", null, Min(23), false)]));

    [Fact]
    public void Entre_dos_predicciones_reparte_el_retraso() =>
        Assert.Equal("Estimado 10:23:00", Ver([En(2, 12), En(4, 34)]));

    [Fact]
    public void Despues_de_la_ultima_prediccion_mantiene_el_retraso() =>
        Assert.Equal("Estimado 10:24:00", Ver([En(2, 14)]));

    [Theory]
    [InlineData(5, false)] // posición de hace 5 minutos
    [InlineData(0, true)] // sin bus
    public void Sin_un_bus_visto_hace_poco_manda_el_horario(double antiguedad, bool sinBus) =>
        Assert.Equal("SegunHorario 10:20:00", Ver([En(3, 23)], antiguedad: antiguedad, sinBus: sinBus));

    [Fact]
    public void Un_bus_detenido_no_es_en_vivo() => Assert.Equal("Estimado 10:23:00", Ver([En(3, 23)], parado: 5));

    [Fact]
    public void Descarta_una_llegada_imposible_por_distancia() =>
        // Tiene 8 minutos: 11 km son 83 km/h, posible; 22 km serían 167 km/h.
        Assert.Equal(("EnVivo 10:19:00", "SegunHorario 10:20:00"), (Ver([En(3, 19)], lat: 36.62), Ver([En(3, 19)], lat: 36.52)));

    [Fact]
    public void Descarta_un_desvio_imposible() => Assert.Equal("SegunHorario 10:20:00", Ver([En(3, 20 + 24 * 60)]));

    [Fact]
    public void Si_repite_el_horario_no_es_en_vivo() => Assert.Equal("SegunHorario 10:20:00", Ver([En(3, 20)]));

    [Fact]
    public void Un_viaje_sin_empezar_no_se_adelanta_y_solo_se_estima()
    {
        Assert.Equal("SegunHorario 10:20:00", Ver([En(3, 15)], viajeDelBus: "anterior"));
        Assert.Equal("Estimado 10:26:00", Ver([En(3, 26)], viajeDelBus: "anterior"));
    }

    [Fact]
    public void Una_cancelacion_solo_vale_para_el_viaje_de_hoy()
    {
        Assert.Equal("Cancelado 10:20:00", Ver([], cancelado: true, sinBus: true));
        Assert.Equal("Cancelado 10:20:00", Ver([En(3, 20) with { Omitida = true }]));
        Assert.Equal("SegunHorario 10:20:00", Ver([], ahora: -23 * 60, cancelado: true, sinBus: true));
    }

    [Theory]
    [InlineData(Etiqueta.EnVivo, -0.5, 2)]
    [InlineData(Etiqueta.Estimado, 5, 3)]
    [InlineData(Etiqueta.EnVivo, 12, 4)]
    [InlineData(Etiqueta.Estimado, 45, 6)]
    [InlineData(Etiqueta.SegunHorario, 5, null)]
    [InlineData(Etiqueta.Cancelado, 5, null)]
    public void El_margen_crece_con_la_antelacion(Etiqueta etiqueta, double minutos, int? margen) =>
        Assert.Equal(margen, Verificador.Margen(etiqueta, TimeSpan.FromMinutes(minutos)));
}
