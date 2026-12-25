namespace YaViene.Nucleo;

public record Punto(double Lat, double Lon)
{
    /// <summary>También descarta NaN, que no cumple ninguna comparación.</summary>
    public bool EsValido => Lat is >= -90 and <= 90 && Lon is >= -180 and <= 180;

    /// <summary>Distancia en línea recta (fórmula del semiverseno).</summary>
    public double MetrosHasta(Punto otro)
    {
        var lat = double.DegreesToRadians(otro.Lat - Lat) / 2;
        var lon = double.DegreesToRadians(otro.Lon - Lon) / 2;
        var a = Math.Pow(Math.Sin(lat), 2)
            + Math.Cos(double.DegreesToRadians(Lat)) * Math.Cos(double.DegreesToRadians(otro.Lat)) * Math.Pow(Math.Sin(lon), 2);
        return 2 * 6_371_000 * Math.Asin(Math.Sqrt(a));
    }
}
