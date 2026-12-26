using YaViene.Importador;
using YaViene.Nucleo;
using static YaViene.Pruebas.HorarioDePrueba;

namespace YaViene.Pruebas;

public class ProximasSalidasTests
{
    private readonly List<Horario> horarios = [];

    /// <summary>Viajes de «Alameda, 5» (01) a «Puerto» (02) que salen a las horas y los días indicados.</summary>
    private void Guardar(string huella, string[] dias, string[] horas, string destino = "Puerto")
    {
        var archivos = Minimo();
        archivos["trips.txt"] = "route_id,service_id,trip_id,trip_headsign" +
            string.Concat(horas.Select((_, i) => $"\nR1,S1,V{i},{destino}"));
        archivos["stop_times.txt"] = "trip_id,arrival_time,departure_time,stop_id,stop_sequence" +
            string.Concat(horas.Select((h, i) => $"\nV{i},{h},{h},01,1\nV{i},47:00:00,47:00:00,02,2"));
        archivos["calendar_dates.txt"] = "service_id,date,exception_type" + string.Concat(dias.Select(d => $"\nS1,{d},1"));
        horarios.Add(Actualizador.Convertir(Leer(archivos) with { Huella = huella }));
    }

    private string[] Salidas(string ahora, string parada = "01") =>
        [.. (ProximasSalidas.Buscar(horarios, "prueba", parada, DateTimeOffset.Parse(ahora)))!.Salidas
            .Select(s => s.Hora.ToString("yyyy-MM-dd HH:mm zzz"))];

    [Fact]
    public void Las_24_30_del_viernes_se_ven_como_las_00_30_del_sabado()
    {
        Guardar("a", ["20270108"], ["24:20:00", "24:30:00"]);

        Assert.Equal(["2027-01-09 00:30 +01:00"], Salidas("2027-01-09T00:25:00+01:00"));
        Assert.Equal(["2027-01-09 00:20 +01:00", "2027-01-09 00:30 +01:00"], Salidas("2027-01-08T23:55:00+01:00"));
    }

    [Fact]
    public void De_noche_junta_los_viajes_de_ayer_hoy_y_manana_en_orden()
    {
        Guardar("a", ["20270108", "20270109"], ["00:10:00", "06:30:00", "24:05:00"]);

        string[] esperadas = ["2027-01-09 00:05 +01:00", "2027-01-09 00:10 +01:00", "2027-01-09 06:30 +01:00", "2027-01-10 00:05 +01:00"];
        Assert.Equal(esperadas, Salidas("2027-01-08T23:58:00+01:00"));
        Assert.Equal(esperadas, Salidas("2027-01-09T00:01:00+01:00"));
    }

    [Fact]
    public void El_dia_del_cambio_de_hora_no_se_descuadra()
    {
        Guardar("a", ["20270328"], ["10:00:00"]);

        Assert.Equal(["2027-03-28 10:00 +02:00"], Salidas("2027-03-28T09:00:00+02:00"));
    }

    [Fact]
    public void En_la_ultima_parada_no_hay_salidas()
    {
        Guardar("a", ["20270108"], ["10:00:00"]);

        Assert.Empty(Salidas("2027-01-08T09:00:00+01:00", parada: "02"));
    }

    [Fact]
    public void Donde_solo_se_puede_bajar_no_hay_salidas()
    {
        var a = Minimo();
        a["stop_times.txt"] = "trip_id,arrival_time,departure_time,stop_id,stop_sequence,pickup_type\nV1,10:00:00,10:00:00,01,1,1\nV1,10:10:00,10:10:00,02,2,0\nV1,10:20:00,10:20:00,01,3,1";
        List<Horario> horarios = [Actualizador.Convertir(Leer(a))];
        SalidasDeParada En(string parada) => ProximasSalidas.Buscar(horarios, "prueba", parada, DateTimeOffset.Parse("2026-12-24T09:00:00+01:00"))!;

        Assert.True(En("01").SoloBajada);
        Assert.Empty(En("01").Salidas);
        Assert.False(En("02").SoloBajada);
        Assert.Single(En("02").Salidas);
    }

    [Fact]
    public void Sin_destino_publicado_usa_la_ultima_parada()
    {
        Guardar("a", ["20270108"], ["10:00:00"], destino: "");

        var salidas = ProximasSalidas.Buscar(horarios, "prueba", "01", DateTimeOffset.Parse("2027-01-08T09:00:00+01:00"));
        Assert.Equal("Puerto", Assert.Single(salidas!.Salidas).Destino);
    }

    [Fact]
    public void Cada_dia_usa_la_ultima_version_que_lo_cubre()
    {
        Guardar("a", ["20270108", "20270109"], ["10:00:00"]);
        Guardar("b", ["20270109", "20270110"], ["11:00:00"]);

        Assert.Equal(["2027-01-08 10:00 +01:00", "2027-01-09 11:00 +01:00"], Salidas("2027-01-08T09:00:00+01:00"));
    }

    [Fact]
    public void Distingue_un_horario_caducado_de_una_parada_que_no_existe()
    {
        Guardar("a", ["20270108"], ["10:00:00"]);
        var ahora = DateTimeOffset.Parse("2027-02-01T09:00:00+01:00");

        Assert.False((ProximasSalidas.Buscar(horarios, "prueba", "01", ahora))!.HorarioVigente);
        Assert.Null(ProximasSalidas.Buscar(horarios, "prueba", "99", ahora));
    }

    private static readonly DateTimeOffset DiezYDiez = DateTimeOffset.Parse("2027-01-08T10:10:00+01:00");

    /// <summary>El viaje V0, con su bus en la parada 01 y una sola predicción.</summary>
    private static Instantanea EnVivo(int orden, double minutos) => new(DiezYDiez, new Dictionary<string, ViajeEnVivo>
    {
        ["V0"] = new(false, [new(orden, null, DiezYDiez.AddMinutes(minutos), null, false)], new("V0", new(36.72, -4.42), DiezYDiez, DiezYDiez)),
    }, new Dictionary<string, Vehiculo>());

    private static string Resumen(Salida s) => $"{s.Hora:HH:mm} {s.Programada:HH:mm} {s.Etiqueta}";

    [Fact]
    public void Un_bus_retrasado_sale_aunque_su_hora_oficial_haya_pasado()
    {
        Guardar("a", ["20270108"], ["10:00:00", "10:30:00"]);

        var r = ProximasSalidas.Buscar(horarios, "prueba", "01", DiezYDiez, EnVivo(orden: 1, minutos: 2));

        Assert.Equal(["10:12 10:00 EnVivo", "10:30 10:30 SegunHorario"], r!.Salidas.Select(Resumen));
    }

    [Fact]
    public void Un_bus_adelantado_que_ya_ha_pasado_no_sale()
    {
        var archivos = Minimo();
        archivos["trips.txt"] = "route_id,service_id,trip_id,trip_headsign\nR1,S1,V0,Puerto";
        archivos["stop_times.txt"] = "trip_id,arrival_time,departure_time,stop_id,stop_sequence\n" +
            "V0,09:55:00,09:55:00,01,1\nV0,10:15:00,10:15:00,02,2\nV0,10:40:00,10:40:00,01,3";
        archivos["calendar_dates.txt"] = "service_id,date,exception_type\nS1,20270108,1";
        horarios.Add(Actualizador.Convertir(Leer(archivos)));

        Assert.Equal("10:15 10:15 SegunHorario", Resumen(Assert.Single((ProximasSalidas.Buscar(horarios, "prueba", "02", DiezYDiez))!.Salidas)));
        Assert.Empty((ProximasSalidas.Buscar(horarios, "prueba", "02", DiezYDiez, EnVivo(orden: 2, minutos: -5)))!.Salidas);
    }

    [Fact]
    public void El_retraso_de_un_bus_llega_a_su_viaje_siguiente()
    {
        var archivos = Minimo();
        archivos["trips.txt"] = "route_id,service_id,trip_id,trip_headsign,block_id\nR1,S1,V0,Puerto,B1\nR1,S1,V1,Puerto,B1\nR1,S1,V2,Puerto,B2";
        archivos["stop_times.txt"] = "trip_id,arrival_time,departure_time,stop_id,stop_sequence\nV0,09:30:00,09:30:00,01,1\nV0,10:15:00,10:15:00,02,2\n" +
            "V1,10:20:00,10:20:00,01,1\nV1,11:00:00,11:00:00,02,2\nV2,10:25:00,10:25:00,01,1\nV2,11:05:00,11:05:00,02,2";
        archivos["calendar_dates.txt"] = "service_id,date,exception_type\nS1,20270108,1";
        horarios.Add(Actualizador.Convertir(Leer(archivos)));
        var bus = new Vehiculo("V0", new(36.715, -4.415), DiezYDiez, DiezYDiez);
        ViajeEnVivo Sale(double minutos) => new(false, [new(1, null, DiezYDiez.AddMinutes(minutos), null, false)], null);
        var enVivo = new Instantanea(DiezYDiez,
            new Dictionary<string, ViajeEnVivo> { ["V1"] = Sale(16), ["V2"] = Sale(21) },
            new Dictionary<string, Vehiculo> { ["657"] = bus });

        var r = ProximasSalidas.Buscar(horarios, "prueba", "01", DiezYDiez, enVivo);

        // V2 también tiene predicción, pero ningún bus conocido la respalda.
        Assert.Equal(["10:25 10:25 SegunHorario", "10:26 10:20 Estimado"], r!.Salidas.Select(Resumen));
    }
}
