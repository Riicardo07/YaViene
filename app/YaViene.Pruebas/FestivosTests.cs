using YaViene.Importador;
using static YaViene.Pruebas.HorarioDePrueba;

namespace YaViene.Pruebas;

public class FestivosTests
{
    [Fact]
    public void Son_los_mismos_que_publica_el_Consorcio_para_2026()
    {
        // Sacados de su calendar_dates.txt del 26-12-2026.
        string[] publicados = ["01-01", "01-06", "02-28", "04-02", "04-03", "05-01", "08-15", "10-12", "11-02", "12-07", "12-08", "12-25"];

        Assert.Equal(publicados, Festivos.EnAndalucia(2026).Order().Select(d => $"{d:MM-dd}"));
    }

    [Theory]
    [InlineData("20261224", "LV")] // jueves laborable
    [InlineData("20261225", "DF")] // festivo publicado: el servicio añadido sustituye al del viernes
    [InlineData("20261227", "DF")]
    [InlineData("20261231", "NV")] // servicio hecho para ese día
    [InlineData("20270106", "DF")] // festivo del año siguiente, que el Consorcio aún no ha añadido
    public void Cada_dia_queda_un_solo_servicio(string dia, string esperado) => Assert.Equal([esperado], ServiciosEl(dia, "LV", "DF", "NV"));

    [Fact]
    public void Una_linea_sin_servicio_de_domingo_no_circula_en_festivo()
    {
        Assert.Equal(["LV"], ServiciosEl("20261224", "LV"));
        Assert.Empty(ServiciosEl("20261225", "LV"));
        Assert.Empty(ServiciosEl("20270106", "LV"));
    }

    private static string[] ServiciosEl(string dia, params string[] servicios)
    {
        var a = Minimo();
        a["calendar.txt"] = "service_id,monday,tuesday,wednesday,thursday,friday,saturday,sunday,start_date,end_date\n" +
            "LV,1,1,1,1,1,0,0,20200101,20301231\nDF,0,0,0,0,0,0,1,20200101,20301231";
        a["calendar_dates.txt"] = "service_id,date,exception_type\nDF,20261225,1\nNV,20261231,1";
        a["trips.txt"] = "route_id,service_id,trip_id,trip_headsign" + string.Concat(servicios.Select(s => $"\nR1,{s},{s},Puerto"));
        a["stop_times.txt"] = "trip_id,arrival_time,departure_time,stop_id,stop_sequence" +
            string.Concat(servicios.Select(s => $"\n{s},10:00:00,10:00:00,01,1\n{s},10:10:00,10:10:00,02,2"));
        return [.. Leer(a, "R", consorcio: true).FechasPorServicio.Where(f => f.Value.Contains(DateOnly.ParseExact(dia, "yyyyMMdd"))).Select(f => f.Key)];
    }

    [Fact]
    public void Corrige_los_nombres_y_las_coordenadas_del_Consorcio()
    {
        var a = Minimo();
        a["calendar_dates.txt"] = "service_id,date,exception_type\nS1,20261224,1";
        a["stops.txt"] = "stop_id,stop_name,stop_lat,stop_lon\n01,Alameda V,36.72,4.42\n02,Puerto,36.71,-4.41";

        var h = Leer(a, "R", consorcio: true);

        Assert.Equal(("Alameda", -4.42), (h.Stops["01"].StopName, h.Stops["01"].StopLon));
        Assert.Empty(Validador.Validar(h).Errores);
    }
}
