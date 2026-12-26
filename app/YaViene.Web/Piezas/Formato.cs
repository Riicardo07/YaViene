using YaViene.Nucleo;

namespace YaViene.Web.Piezas;

public static class Formato
{
    public static string Metros(int metros) => metros < 1000 ? $"{metros / 10 * 10} m" : $"{Coma(metros / 1000.0, 1)} km";

    public static string Minutos(TimeSpan t) => (int)Math.Round(t.TotalMinutes) is var m && m < 60 ? $"{m} min" : $"{m / 60} h {m % 60:00} min";

    public static string Precio(decimal? euros) => euros switch { null => "Precio no disponible", 0 => "Gratis", { } e => $"{Coma((double)e, 2)} €" };

    /// <summary>La hora y, si no es hoy, también el día.</summary>
    public static string Hora(DateTimeOffset hora) => DateOnly.FromDateTime(hora.DateTime) == Estado.Hoy
        ? $"{hora:HH:mm}" : $"{Textos.DiaDeLaSemana(DateOnly.FromDateTime(hora.DateTime))} {hora:HH:mm}";

    public static string Operador(string id) => id switch { "emt" => "Bus EMT", "metro" => "Metro", "renfe" => "Cercanías", "consorcio" => "Bus interurbano", _ => id };

    /// <summary>Negro o blanco, el que mejor se lea: algunos colores oficiales vienen con un texto que no se distingue.</summary>
    public static string TextoSobre(string color)
    {
        double Luz(int i)
        {
            var c = Convert.ToInt32(color.Substring(i, 2), 16) / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Luz(0) + 0.7152 * Luz(2) + 0.0722 * Luz(4) > 0.179 ? "#000" : "#fff";
    }

    private static string Coma(double n, int decimales) => n.ToString($"F{decimales}").Replace('.', ',');
}
