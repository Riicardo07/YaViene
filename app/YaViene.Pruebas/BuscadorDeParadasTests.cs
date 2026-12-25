using YaViene.Importador;
using YaViene.Nucleo;
using static YaViene.Pruebas.HorarioDePrueba;

namespace YaViene.Pruebas;

public class BuscadorDeParadasTests
{
    private readonly List<Horario> horarios = [];

    private static readonly DateOnly Hoy = new(2026, 12, 24);

    private void Guardar(string huella = "a", string dia = "20261224", string puerto = "Puerto")
    {
        var archivos = Minimo();
        archivos["stops.txt"] = "stop_id,stop_name,stop_lat,stop_lon,stop_code\n01,Estación María Zambrano,36.72,-4.42,103\n" +
            $"02,{puerto},36.71,-4.41,210\n03,Avenida de la Estación,36.70,-4.40,1030\n04,Estación - Entrada,36.70,-4.40,";
        archivos["routes.txt"] = "route_id,route_short_name,route_long_name,route_type\nR1,10,Centro,3\nR2,2,Centro,3";
        archivos["trips.txt"] = "route_id,service_id,trip_id,trip_headsign\nR1,S1,V1,Puerto\nR2,S1,V2,Puerto";
        archivos["stop_times.txt"] += "\nV2,10:00:00,10:00:00,01,1\nV2,10:10:00,10:10:00,02,2\nV2,10:20:00,10:20:00,03,3";
        archivos["calendar_dates.txt"] = $"service_id,date,exception_type\nS1,{dia},1";
        horarios.Add(Actualizador.Convertir(Leer(archivos) with { Huella = huella }));
    }

    private string[] Nombres(string? texto, Punto? cerca = null) =>
        [.. (BuscadorDeParadas.Buscar(horarios, texto, cerca, Hoy)).Select(p => p.Parada.Nombre)];

    [Fact]
    public void Ignora_tildes_mayusculas_y_el_orden_de_las_palabras()
    {
        Guardar();

        Assert.Equal(["Estación María Zambrano"], Nombres("zambrano MARIA"));
        Assert.Empty(Nombres("zambrano puerto"));
    }

    [Fact]
    public void Primero_las_que_empiezan_por_el_texto_y_sin_accesos()
    {
        Guardar();

        Assert.Equal(["Estación María Zambrano", "Avenida de la Estación"], Nombres("estacion"));
    }

    [Fact]
    public void Con_ubicacion_ordena_por_distancia()
    {
        Guardar();
        var cerca = new Punto(36.70, -4.40);

        Assert.Equal(["Avenida de la Estación", "Puerto", "Estación María Zambrano"], Nombres(null, cerca));
        Assert.Equal(["Avenida de la Estación", "Estación María Zambrano"], Nombres("estacion", cerca));
        // 0,01° de latitud son 1.112 m y 0,01° de longitud aquí son 891 m: en diagonal, 1.425 m.
        Assert.InRange((BuscadorDeParadas.Buscar(horarios, "puerto", cerca, Hoy))[0].Metros!.Value, 1_420, 1_430);
    }

    [Fact]
    public void Cada_parada_lleva_sus_lineas_en_orden()
    {
        Guardar();

        Assert.Equal(["2", "10"], (BuscadorDeParadas.Buscar(horarios, "puerto", null, Hoy)).Single().Lineas);
    }

    [Fact]
    public void Usa_el_horario_de_hoy_aunque_haya_otro_mas_nuevo()
    {
        Guardar();
        Guardar("b", "20270301", "Puerto nuevo");

        Assert.Equal(["Puerto"], Nombres("puerto"));
    }

    [Fact]
    public void Encuentra_una_parada_por_el_numero_de_su_poste()
    {
        Guardar();

        // 02 es su identificador interno, que no se ve en la calle; 1030 solo empieza igual.
        Assert.Equal(["Estación María Zambrano"], Nombres("103"));
        Assert.Empty(Nombres("02"));
    }
}
