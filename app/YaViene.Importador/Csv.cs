using System.Text;

namespace YaViene.Importador;

/// <summary>Una fila de un archivo GTFS. Los campos se piden por nombre porque cada operador los ordena a su manera.</summary>
public readonly struct Fila(Dictionary<string, int> columnas, string[] valores)
{
    /// <summary>Valor del campo, o cadena vacía si el operador no lo publica.</summary>
    public string this[string columna] =>
        columnas.TryGetValue(columna, out var i) && i < valores.Length ? valores[i] : "";

    public string Obligatorio(string columna) =>
        this[columna] is { Length: > 0 } valor ? valor : throw new InvalidDataException($"falta {columna}");
}

public static class Csv
{
    /// <summary>Convierte cada fila. Si alguna está mal, el error dice el archivo y la fila.</summary>
    // shortcut: no admite saltos de línea dentro de un campo; ampliar si algún operador los usa.
    public static IEnumerable<T> Leer<T>(Stream archivo, string nombre, Func<Fila, T> convertir)
    {
        using var lector = new StreamReader(archivo, Encoding.UTF8);
        var cabecera = Partir(lector.ReadLine() ?? throw new InvalidDataException($"{nombre} está vacío"));
        var columnas = cabecera.Select((columna, i) => (columna, i)).ToDictionary(c => c.columna, c => c.i);

        for (var fila = 2; lector.ReadLine() is { } linea; fila++)
        {
            if (string.IsNullOrWhiteSpace(linea)) continue;
            T valor;
            try
            {
                var valores = Partir(linea);
                if (valores.Length > cabecera.Length) throw new InvalidDataException("sobran campos");
                valor = convertir(new Fila(columnas, valores));
            }
            catch (Exception e) when (e is InvalidDataException or FormatException or OverflowException)
            {
                throw new InvalidDataException($"{nombre}, fila {fila}: {e.Message}", e);
            }
            yield return valor;
        }
    }

    /// <summary>Separa una línea por comas. Quita los espacios de los extremos: Renfe rellena los campos con ellos.</summary>
    public static string[] Partir(string linea)
    {
        if (!linea.Contains('"')) return linea.Split(',', StringSplitOptions.TrimEntries);

        var campos = new List<string>();
        var campo = new StringBuilder();
        var entreComillas = false;
        for (var i = 0; i < linea.Length; i++)
        {
            var c = linea[i];
            if (c == '"' && entreComillas && i + 1 < linea.Length && linea[i + 1] == '"') { campo.Append('"'); i++; }
            else if (c == '"') entreComillas = !entreComillas;
            else if (c == ',' && !entreComillas) { campos.Add(campo.ToString().Trim()); campo.Clear(); }
            else campo.Append(c);
        }
        if (entreComillas) throw new InvalidDataException("comillas sin cerrar");
        campos.Add(campo.ToString().Trim());
        return [.. campos];
    }
}
