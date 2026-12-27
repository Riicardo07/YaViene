using YaViene.Importador;
using YaViene.Nucleo;
using static YaViene.Pruebas.HorarioDePrueba;

namespace YaViene.Pruebas;

public class ActualizadorTests
{
    private static readonly DateOnly Hoy = new(2027, 1, 8);

    private static Horario Con(int viajes, params string[] dias)
    {
        var a = Minimo();
        a["trips.txt"] = "route_id,service_id,trip_id,trip_headsign,block_id" + string.Concat(Enumerable.Range(0, viajes).Select(i => $"\nR1,S1,V{i},Puerto,B{i}"));
        a["stop_times.txt"] = "trip_id,arrival_time,departure_time,stop_id,stop_sequence" +
            string.Concat(Enumerable.Range(0, viajes).Select(i => $"\nV{i},{10 + i}:00:00,{10 + i}:01:00,01,1\nV{i},{10 + i}:20:00,{10 + i}:21:00,02,5"));
        a["calendar_dates.txt"] = "service_id,date,exception_type" + string.Concat(dias.Select(d => $"\nS1,{d},1"));
        return Actualizador.Convertir(Leer(a));
    }

    [Fact]
    public void Agrupa_los_viajes_que_hacen_lo_mismo_a_distinta_hora()
    {
        var r = Assert.Single(Con(3, "20270108").Recorridos);

        Assert.Equal([new(0, 1, -60, 0), new(1, 5, 1_140, 1_200)], r.Pasos);
        Assert.Equal([36_060, 39_660, 43_260], r.Viajes.Select(v => v.Inicio));
    }

    [Fact]
    public void El_archivo_conserva_todo_el_horario()
    {
        var antes = Zonas.Poner(Con(3, "20270108", "20270110"), new Dictionary<string, int> { ["02"] = 3 });
        var despues = Assert.Single(Archivo.Leer(Archivo.Escribir([antes])));

        Assert.Equal((antes.Operador, antes.Huella), (despues.Operador, despues.Huella));
        Assert.Equal(antes.Paradas.Select(p => (p.Id, p.Nombre, p.Codigo, p.Zona)), despues.Paradas.Select(p => (p.Id, p.Nombre, p.Codigo, p.Zona)));
        // Las coordenadas se guardan con menos decimales: como mucho se mueven un par de metros.
        Assert.All(antes.Paradas.Zip(despues.Paradas), p => Assert.True(p.First.Punto.MetrosHasta(p.Second.Punto) < 2));
        Assert.Equal(antes.Servicios, despues.Servicios);
        var (a, d) = (antes.Recorridos[0], despues.Recorridos[0]);
        Assert.Equal((a.Linea, a.Destino), (d.Linea, d.Destino));
        Assert.Equal(a.Pasos, d.Pasos);
        Assert.Equal(a.Viajes, d.Viajes);
        Assert.Equal(antes.Codigos, despues.Codigos);
        Assert.Equal(antes.Colores, despues.Colores);
    }

    [Fact]
    public void El_archivo_conserva_donde_no_se_puede_subir_o_bajar()
    {
        var a = Minimo();
        a["stop_times.txt"] = "trip_id,arrival_time,departure_time,stop_id,stop_sequence,pickup_type,drop_off_type\nV1,10:00:00,10:00:00,01,1,0,1\nV1,10:10:00,10:10:00,02,2,1,0";
        var pasos = Archivo.Leer(Archivo.Escribir([Actualizador.Convertir(Leer(a))]))[0].Recorridos[0].Pasos;

        Assert.Equal([(true, false), (false, true)], pasos.Select(p => (p.Subir, p.Bajar)));
    }

    [Fact]
    public void Detecta_un_dia_que_se_queda_con_menos_de_la_mitad_de_viajes()
    {
        Assert.Null(Actualizador.CambioBrusco([], Con(1, "20270108"), Hoy)); // aún no hay con qué comparar
        Horario[] publicados = [Con(10, "20270108", "20270109")];

        Assert.Null(Actualizador.CambioBrusco(publicados, Con(5, "20270108", "20270109"), Hoy));
        Assert.Equal("el 08-01-2027 pasaría de 10 a 4 viajes", Actualizador.CambioBrusco(publicados, Con(4, "20270108", "20270109"), Hoy));
        // Un horario que empieza más tarde no cambia los días anteriores.
        Assert.Null(Actualizador.CambioBrusco(publicados, Con(4, "20270301"), Hoy));
    }

    [Fact]
    public void Solo_conserva_el_horario_anterior_mientras_haga_falta()
    {
        var actual = Con(1, "20270101", "20270110");
        var otro = Con(1, "20270108") with { Operador = "otro" };

        // Empieza dentro de unos días: hasta entonces manda el actual.
        Assert.Equal(3, Actualizador.Anadir([actual, otro], Con(1, "20270111", "20270301"), Hoy).Count);
        // Empieza hoy: el actual aún hace falta por los viajes de ayer que acaban de madrugada.
        Assert.Equal(3, Actualizador.Anadir([actual, otro], Con(1, "20270108", "20270301"), Hoy).Count);
        // Cubre ya desde ayer: el actual sobra, el de otro operador no.
        Assert.Equal(["otro", "prueba"], Actualizador.Anadir([actual, otro], Con(1, "20270107", "20270301"), Hoy).Select(h => h.Operador));
    }
}
