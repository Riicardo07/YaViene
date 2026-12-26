using YaViene.Importador;
using static YaViene.Pruebas.HorarioDePrueba;

namespace YaViene.Pruebas;

public class LectorGtfsTests
{
    [Fact]
    public void Lee_un_horario_correcto()
    {
        var h = Leer(Minimo());

        Assert.Equal("Alameda, 5", h.Stops["01"].StopName); // coma entre comillas y cero inicial
        Assert.Equal(90_600, h.StopTimes[1].ArrivalTime);
        Assert.Equal([new DateOnly(2026, 12, 24)], h.FechasPorServicio["S1"]);
        Assert.Empty(Validador.Validar(h).Errores);
    }

    [Fact]
    public void El_calendario_semanal_respeta_las_excepciones()
    {
        var a = Minimo();
        // Del lunes 21 al domingo 27: circula lunes y viernes. El viernes 25 se quita y el domingo 27 se añade.
        a["calendar.txt"] = "service_id,monday,tuesday,wednesday,thursday,friday,saturday,sunday,start_date,end_date\nS1,1,0,0,0,1,0,0,20261221,20261227";
        a["calendar_dates.txt"] = "service_id,date,exception_type\nS1,20261225,2\nS1,20261227,1";

        Assert.Equal([new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 27)], Leer(a).FechasPorServicio["S1"]);
    }

    [Fact]
    public void De_Renfe_solo_quedan_las_lineas_de_Malaga_y_sin_espacios_de_relleno()
    {
        var a = Minimo();
        a["routes.txt"] = "route_id,route_short_name,route_long_name,route_type   \n32T1  ,C1  ,Fuengirola   ,2   \n10T1,C1,Madrid,2";
        a["trips.txt"] = "route_id,service_id,trip_id,trip_headsign\n32T1,S1,V1,   \n10T1,S1,V2,";
        a["stop_times.txt"] += "\nV2,10:00:00,10:00:00,99,1";
        a["stops.txt"] += "\n99,Atocha,,"; // sin posición: no es de Málaga y no debe molestar

        var h = Leer(a, prefijo: "32T");

        Assert.Equal("C1", Assert.Single(h.Routes.Values).RouteShortName);
        Assert.Equal("V1", Assert.Single(h.Trips.Values).TripId);
        Assert.Equal(2, h.StopTimes.Count);
        Assert.DoesNotContain("99", h.Stops.Keys);
        Assert.Empty(Validador.Validar(h).Errores);
    }

    [Theory]
    [InlineData("trips.txt", "R1,S1,V1", "R9,S1,V1", "línea que no existe")]
    [InlineData("trips.txt", "R1,S1,V1", "R1,S9,V1", "no circulan ningún día")]
    [InlineData("trips.txt", "R1,S1,V1", "R1,S1,V9", "de un viaje que no existe")]
    [InlineData("stop_times.txt", ",02,2", ",77,2", "parada que no existe")]
    [InlineData("stop_times.txt", "25:10:00,25:10:30", "01:10:00,01:10:30", "retroceden")]
    [InlineData("stops.txt", "36.71,-4.41", "40.41,-3.70", "fuera de la provincia")]
    public void El_validador_detecta_datos_rotos(string archivo, string bueno, string malo, string esperado)
    {
        var a = Minimo();
        a[archivo] = a[archivo].Replace(bueno, malo);

        Assert.Contains(Validador.Validar(Leer(a)).Errores, p => p.Contains(esperado));
    }

    [Theory]
    [InlineData("stop_times.txt", "25:10:00", "25:70:00", "stop_times.txt, fila 3")]
    [InlineData("stops.txt", "\"Alameda, 5\"", "\"Alameda, 5", "stops.txt, fila 2: comillas sin cerrar")]
    [InlineData("stops.txt", "Puerto", "Puerto,sobra,de,mas", "stops.txt, fila 3: sobran campos")]
    [InlineData("stops.txt", "02,Puerto", "01,Puerto", "Stop repetido: 01")]
    public void Un_archivo_mal_formado_se_rechaza_diciendo_donde(string archivo, string bueno, string malo, string esperado)
    {
        var a = Minimo();
        a[archivo] = a[archivo].Replace(bueno, malo);

        Assert.Contains(esperado, Assert.Throws<InvalidDataException>(() => Leer(a)).Message);
    }

    [Fact]
    public void Un_viaje_sin_horas_es_un_aviso_y_no_impide_usar_el_horario()
    {
        var a = Minimo();
        a["trips.txt"] += "\nR1,S1,V2,Puerto";

        var v = Validador.Validar(Leer(a));

        Assert.Empty(v.Errores);
        Assert.Contains("V2", Assert.Single(v.Avisos));
    }

    [Fact]
    public void Falta_un_archivo_obligatorio()
    {
        var a = Minimo();
        a.Remove("stops.txt");

        Assert.Equal("falta stops.txt", Assert.Throws<InvalidDataException>(() => Leer(a)).Message);
    }

    [Fact]
    public void La_huella_depende_de_los_datos_y_no_del_archivo()
    {
        var a = Minimo();
        var original = Leer(a).Huella;
        a["feed_info.txt"] = "feed_version\notra";
        a["stops.txt"] = "stop_id,stop_name,stop_lat,stop_lon\n02,Puerto,36.71,-4.41\n01,\"Alameda, 5\",36.72,-4.42"; // otro orden
        a["calendar_dates.txt"] += "\nS9,20261225,1"; // servicio que ningún viaje usa
        Assert.Equal(original, Leer(a).Huella);

        a["calendar_dates.txt"] += "\nS1,20261225,1";
        Assert.NotEqual(original, Leer(a).Huella);
    }
}
