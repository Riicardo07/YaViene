namespace YaViene.Nucleo;

/// <summary>Lo poco de español que necesitamos. Así la aplicación no carga el paquete de idiomas de .NET, que pesa 550 KB.</summary>
public static class Textos
{
    private static readonly string[] Dias = ["domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado"];

    public static string DiaDeLaSemana(DateOnly dia) => Dias[(int)dia.DayOfWeek];

    /// <summary>En minúsculas y sin tildes, para comparar lo que escribe una persona.</summary>
    public static string Simple(string texto) => string.Create(texto.Length, texto, (destino, origen) =>
    {
        for (var i = 0; i < destino.Length; i++)
            destino[i] = char.ToLowerInvariant(origen[i]) switch
            {
                'á' or 'à' => 'a',
                'é' or 'è' => 'e',
                'í' or 'ï' => 'i',
                'ó' or 'ò' => 'o',
                'ú' or 'ü' => 'u',
                'ñ' => 'n',
                var c => c,
            };
    });

    /// <summary>Ordena líneas y códigos como una persona: 2, 10, 37, A, N1.</summary>
    public static (int Numero, string Texto) Orden(string codigo) => (int.TryParse(codigo, out var n) ? n : int.MaxValue, codigo);
}
