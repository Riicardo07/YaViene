using YaViene.Importador;
using YaViene.Nucleo;
using static YaViene.Pruebas.HorarioDePrueba;

namespace YaViene.Pruebas;

public class ZonasTests
{
    [Theory]
    [InlineData("A", 1)]
    [InlineData("E", 5)]
    [InlineData("3", 3)]
    [InlineData("--", 0)]
    [InlineData("F", 0)]
    [InlineData(null, 0)]
    public void La_API_las_nombra_de_dos_maneras(string? zona, int esperada) => Assert.Equal(esperada, Zonas.Numero(zona));

    [Fact]
    public void Una_parada_sin_zona_toma_la_de_otra_muy_cercana()
    {
        var a = Minimo();
        // 02 está a unos 110 m de 01, y 03, a varios kilómetros.
        a["stops.txt"] = "stop_id,stop_name,stop_lat,stop_lon\n01,Pueblo,36.600,-4.52\n02,Pueblo,36.601,-4.52\n03,Lejos,36.700,-4.52";
        var h = Zonas.Poner(Actualizador.Convertir(Leer(a)), new Dictionary<string, int> { ["01"] = 2 });

        Assert.Equal([2, 2, 0], h.Paradas.Select(p => p.Zona));
    }

    [Fact]
    public void Si_cambian_las_zonas_es_otro_horario()
    {
        var h = Actualizador.Convertir(Leer(Minimo()));

        Assert.NotEqual(Zonas.Poner(h, new Dictionary<string, int> { ["01"] = 1 }).Huella, Zonas.Poner(h, new Dictionary<string, int> { ["01"] = 2 }).Huella);
    }
}
