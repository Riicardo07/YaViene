using YaViene.Nucleo;

namespace YaViene.Pruebas;

/// <summary>Una calle recta de oeste a este, con una parada cada kilómetro y medio: A, B, C y D.</summary>
public class PlanificadorTests
{
    private static readonly DateOnly Dia = new(2027, 1, 8);
    private static Punto En(double km) => new(36.72, -4.50 + km / 89.2);
    private static readonly Parada[] Paradas = [.. "ABCD".Select((c, i) => new Parada($"{c}", $"Parada {c}", En(i * 1.5), $"{i}"))];
    private static DateTimeOffset Las(string hora) => DateTimeOffset.Parse($"2027-01-08T{hora}+01:00");

    /// <param name="recorridos">Línea, paradas por las que pasa, minutos entre ellas y horas de salida.</param>
    private static Horario Operador(string id, params (string Linea, string Pasa, int Minutos, string[] Salidas)[] recorridos) =>
        new(id, "", Paradas, [], [[Dia]], [.. recorridos.Select(r => new Recorrido(r.Linea, "",
            [.. r.Pasa.Select((c, i) => new PasoRelativo(c - 'A', i, i * r.Minutos * 60, i * r.Minutos * 60))],
            [.. r.Salidas.Select(s => new Viaje(0, (int)TimeSpan.Parse(s).TotalSeconds))]))], () => []);

    private static string Resumen(Ruta r) =>
        $"{r.Sale:HH:mm}-{r.Llega:HH:mm} {string.Join('+', r.Tramos.Where(t => !t.APie).Select(t => t.Linea))} {r.Precio?.ToString(new System.Globalization.CultureInfo("es-ES"))}";

    [Fact]
    public void Primero_la_mas_rapida_y_despues_la_mas_barata()
    {
        var p = new Planificador([
            Operador("emt", ("1", "ABCD", 10, ["10:05", "10:20"]), ("A", "AD", 12, ["10:05"])),
            Operador("metro", ("L1", "AD", 25, ["10:10"]))]);

        // La línea A del aeropuerto llega antes, pero cuesta 4 €; el metro llega a la vez que la 1 y es más barato.
        Assert.Equal(["10:04-10:17 A 4,00", "10:09-10:35 L1 1,35"], p.Buscar(En(0), En(4.5), Las("10:00")).Select(Resumen));
    }

    [Fact]
    public void Con_hora_de_llegada_sale_lo_mas_tarde_posible()
    {
        var p = new Planificador([Operador("emt", ("1", "ABCD", 10, ["10:00", "10:20", "10:40"]))]);

        Assert.Equal(["10:19-10:50 1 1,40"], p.Buscar(En(0), En(4.5), Las("11:00"), llegando: true).Select(Resumen));
    }

    [Fact]
    public void El_transbordo_deja_margen_y_no_hace_esperar_de_mas()
    {
        var p = new Planificador([Operador("emt", ("1", "AB", 10, ["10:05", "10:20", "10:30"]), ("2", "BCD", 10, ["10:15", "10:40"]))]);

        var r = Assert.Single(p.Buscar(En(0), En(4.5), Las("10:00")));

        // El de las 10:05 llega a las 10:15, justo cuando sale el otro: no da tiempo. Con el de las 10:20 basta para el de las 10:40.
        Assert.Equal("10:19-11:00 1+2 2,80", Resumen(r));
        Assert.Equal(1, r.Transbordos);
        Assert.Equal(["A", "B"], r.Tramos[1].Paradas.Select(x => x.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Un_interurbano_no_hace_de_urbano(bool llegando)
    {
        var h = Operador("consorcio", ("M-110", "ABCD", 10, ["10:05"]));
        // Al salir de Málaga (A y B) solo recoge; la gente baja en C y D.
        var pasos = h.Recorridos[0].Pasos.Select((p, i) => p with { Subir = i < 2, Bajar = i >= 2 }).ToArray();
        var p = new Planificador([h with { Recorridos = [h.Recorridos[0] with { Pasos = pasos }] }]);
        string[] Lineas(double de, double a) =>
            [.. p.Buscar(En(de), En(a), Las(llegando ? "11:00" : "10:00"), llegando).SelectMany(r => r.Tramos).Where(t => !t.APie).Select(t => t.Linea)];

        Assert.Equal(["M-110"], Lineas(0, 4.5));
        Assert.Empty(Lineas(0, 1.5));
        Assert.Empty(Lineas(3, 4.5));
    }

    [Fact]
    public void De_madrugada_usa_los_viajes_del_dia_anterior()
    {
        var p = new Planificador([Operador("emt", ("N1", "ABCD", 10, ["1.00:30"]))]);

        Assert.Equal("2027-01-09 00:30", $"{Assert.Single(p.Buscar(En(0), En(4.5), Las("23:50").AddMinutes(20))).Tramos[1].Sale:yyyy-MM-dd HH:mm}");
    }

    [Fact]
    public void Si_esta_cerca_propone_ir_a_pie()
    {
        var r = Assert.Single(new Planificador([Operador("emt", ("1", "ABCD", 10, ["12:00"]))]).Buscar(En(0), En(0.5), Las("10:00")));

        Assert.True(r is { Precio: 0, Tramos: [{ APie: true }] });
        Assert.InRange(r.Dura.TotalMinutes, 8, 9); // 650 m andando
    }

    [Fact]
    public void El_precio_de_Cercanias_cuenta_las_zonas_que_cruza()
    {
        Tramo Tren(params string[] ids) => new("renfe", "C1", "", "", [.. ids.Select(i => new Parada(i, "", En(0), ""))], "", "", En(0), En(0), default, default);

        Assert.Equal(1.80m, Tarifas.Precio([Tren("54517", "54505")])); // centro y aeropuerto
        Assert.Equal(3.60m, Tarifas.Precio([Tren("54517", "54516")])); // centro y Fuengirola
        Assert.Equal(2.05m, Tarifas.Precio([Tren("54410", "54517"), Tren("54517", "54509")])); // de una línea a otra, por el centro
        Assert.Null(Tarifas.Precio([Tren("54517", "99999")]));
    }

    [Fact]
    public void El_precio_de_un_interurbano_depende_de_las_zonas_donde_se_sube_y_se_baja()
    {
        Tramo Bus(string linea, params int[] zonas) => new("consorcio", linea, "", "", [.. zonas.Select(z => new Parada("", "", En(0), "", z))], "", "", En(0), En(0), default, default);

        Assert.Equal(1.60m, Tarifas.Precio([Bus("M-120", 2, 3, 2)])); // cruza otra zona, pero empieza y acaba en la misma
        Assert.Equal(2.50m, Tarifas.Precio([Bus("M-113", 1, 2, 3)])); // Málaga y Fuengirola
        Assert.Equal(6.25m, Tarifas.Precio([Bus("M-253", 5, 1)])); // Antequera y Málaga
        Assert.Equal(4.10m, Tarifas.Precio([Bus("M-113", 1, 3), Bus("M-122", 3, 3)])); // dos billetes
        Assert.Equal(3.50m, Tarifas.Precio([Bus("M-168", 1, 2)]));
        Assert.Null(Tarifas.Precio([Bus("M-103", 2, 0)]));
    }
}
