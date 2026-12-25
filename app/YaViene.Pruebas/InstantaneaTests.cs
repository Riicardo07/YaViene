using Google.Protobuf;
using YaViene.Nucleo;
using YaViene.Nucleo.GtfsRt;

namespace YaViene.Pruebas;

public class InstantaneaTests
{
    private static readonly DateTimeOffset Inicio = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private static byte[] Posicion(float lat, int minuto) => new FeedMessage
    {
        Entity = { new FeedEntity { Vehicle = new VehiclePosition
        {
            Trip = new TripDescriptor { TripId = "V1" },
            Position = new Position { Latitude = lat, Longitude = -4.42f },
            Timestamp = (ulong)Inicio.AddMinutes(minuto).ToUnixTimeSeconds(),
            Vehicle = new VehicleDescriptor { Id = "657" },
        } } },
    }.ToByteArray();

    private static byte[] Predicciones() => new FeedMessage
    {
        Entity =
        {
            Viaje("V1", new StopTimeUpdate { StopSequence = 16, Arrival = new StopTimeEvent { Time = 1_800_000_060 } }),
            Viaje("V2", new StopTimeUpdate { StopSequence = 1, ScheduleRelationship = StopTimeUpdate.Types.ScheduleRelationship.NoData }),
        },
    }.ToByteArray();

    private static FeedEntity Viaje(string id, StopTimeUpdate paso) => new()
    {
        TripUpdate = new TripUpdate { Trip = new TripDescriptor { TripId = id }, StopTimeUpdate = { paso } },
    };

    [Fact]
    public void Une_cada_viaje_con_su_vehiculo()
    {
        var i = Instantanea.Leer([.. Predicciones(), .. Posicion(36.72f, 0)], null, Inicio);

        Assert.Equal(new Prediccion(16, null, Inicio.AddMinutes(1), null, false), Assert.Single(i.Viajes["V1"].Predicciones));
        Assert.Equal("V1", i.Viajes["V1"].Vehiculo!.Viaje);
        Assert.Null(i.Viajes["V2"].Vehiculo);
        Assert.Empty(i.Viajes["V2"].Predicciones);
    }

    [Fact]
    public void Sabe_desde_cuando_esta_parado()
    {
        var a = Instantanea.Leer([.. Predicciones(), .. Posicion(36.72f, 0)], null, Inicio);
        var b = Instantanea.Leer([.. Predicciones(), .. Posicion(36.7201f, 4)], a, Inicio.AddMinutes(4)); // 11 m
        var c = Instantanea.Leer([.. Predicciones(), .. Posicion(36.73f, 5)], b, Inicio.AddMinutes(5)); // 1 km

        Assert.Equal((Inicio, Inicio.AddMinutes(4)), (b.Vehiculos["657"].ParadoDesde, b.Vehiculos["657"].Hora));
        Assert.Equal(Inicio.AddMinutes(5), c.Vehiculos["657"].ParadoDesde);
    }

    [Fact]
    public void Detecta_una_respuesta_a_medias()
    {
        var completa = Instantanea.Leer([.. Predicciones(), .. Posicion(36.72f, 0)], null, Inicio);
        var vacia = Instantanea.Leer(Posicion(36.72f, 1), completa, Inicio.AddMinutes(1));

        Assert.True(vacia.EstaAMedias(completa));
        Assert.False(completa.EstaAMedias(completa));
        Assert.False(completa.EstaAMedias(vacia));
    }
}
