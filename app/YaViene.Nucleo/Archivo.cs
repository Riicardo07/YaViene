using System.IO.Compression;
using System.Text;

namespace YaViene.Nucleo;

/// <summary>El archivo de horarios que descarga la aplicación.</summary>
public static class Archivo
{
    private const int Formato = 4;

    /// <summary>Lleva el formato: una aplicación antigua no debe recibir uno que no entiende.</summary>
    public const string Nombre = "horarios4.bin";

    /// <param name="horarios">Los de un mismo operador, del más antiguo al más nuevo.</param>
    public static byte[] Escribir(IReadOnlyCollection<Horario> horarios)
    {
        var salida = new MemoryStream();
        using (var gzip = new GZipStream(salida, CompressionLevel.SmallestSize)) gzip.Write(Bloque(w =>
        {
            w.Write7BitEncodedInt(Formato);
            Lista(w, horarios, h =>
            {
                w.Write(h.Operador);
                w.Write(h.Huella);
                Lista(w, h.Paradas, p => { w.Write(p.Id); w.Write(p.Nombre); w.Write((float)p.Punto.Lat); w.Write((float)p.Punto.Lon); w.Write(p.Codigo); w.Write7BitEncodedInt(p.Zona); });
                Lista(w, h.Colores, c => { w.Write(c.Key); w.Write(c.Value); });
                Lista(w, h.Servicios, dias => Lista(w, [.. dias.Order()], d => w.Write7BitEncodedInt(d.DayNumber)));
                Lista(w, h.Recorridos, r =>
                {
                    w.Write(r.Linea);
                    w.Write(r.Destino);
                    var antes = default(PasoRelativo);
                    Lista(w, r.Pasos, p =>
                    {
                        w.Write7BitEncodedInt(p.Parada);
                        w.Write7BitEncodedInt(p.Orden);
                        // Solo la diferencia con el paso anterior: números pequeños y repetidos, que se comprimen mucho mejor.
                        w.Write7BitEncodedInt(p.Llegada - antes.Salida);
                        w.Write7BitEncodedInt(p.Salida - p.Llegada);
                        w.Write7BitEncodedInt((p.Subir ? 1 : 0) + (p.Bajar ? 2 : 0));
                        antes = p;
                    });
                    Lista(w, r.Viajes, v => { w.Write7BitEncodedInt(v.Servicio); w.Write7BitEncodedInt(v.Inicio); });
                });
                // Con su tamaño delante, para poder saltárselo al leer.
                var codigos = Bloque(c => Lista(c, h.Codigos, r => Lista(c, r, v => { c.Write(v.Id); c.Write(v.Bloque); })));
                w.Write7BitEncodedInt(codigos.Length);
                w.Write(codigos);
            });
        }));
        return salida.ToArray();
    }

    public static Horario[] Leer(byte[] archivo)
    {
        // Primero se descomprime todo: en el navegador, pedirlo número a número tarda mucho más.
        var datos = new MemoryStream();
        using (var gzip = new GZipStream(new MemoryStream(archivo), CompressionMode.Decompress)) gzip.CopyTo(datos);
        var r = new Lector(datos.ToArray(), 0);
        if (r.Numero() is var formato && formato != Formato) throw new InvalidDataException($"formato {formato} desconocido");
        return r.Lista(() => new Horario(r.Texto(), r.Texto(),
            r.Lista(() => new Parada(r.Texto(), r.Texto(), new(r.Decimal(), r.Decimal()), r.Texto(), r.Numero())),
            r.Lista(() => (r.Texto(), r.Texto())).ToDictionary(),
            r.Lista(() => r.Lista(() => DateOnly.FromDayNumber(r.Numero())).ToHashSet()),
            r.Lista(() =>
            {
                var (linea, destino) = (r.Texto(), r.Texto());
                var pasos = new PasoRelativo[r.Numero()];
                for (int i = 0, hora = 0; i < pasos.Length; i++)
                {
                    var (parada, orden) = (r.Numero(), r.Numero());
                    var llegada = hora + r.Numero();
                    hora = llegada + r.Numero();
                    var permite = r.Numero();
                    pasos[i] = new(parada, orden, llegada, hora, (permite & 1) != 0, (permite & 2) != 0);
                }
                var viajes = new Viaje[r.Numero()];
                for (var i = 0; i < viajes.Length; i++) viajes[i] = new(r.Numero(), r.Numero());
                return new Recorrido(linea, destino, pasos, viajes);
            }),
            r.Aparte(c => c.Lista(() => c.Lista(() => new Codigo(c.Texto(), c.Texto()))))));
    }

    private static byte[] Bloque(Action<BinaryWriter> escribir)
    {
        var bloque = new MemoryStream();
        using (var w = new BinaryWriter(bloque)) escribir(w);
        return bloque.ToArray();
    }

    private static void Lista<T>(BinaryWriter w, IReadOnlyCollection<T> elementos, Action<T> escribir)
    {
        w.Write7BitEncodedInt(elementos.Count);
        foreach (var e in elementos) escribir(e);
    }

    /// <summary>Lee lo que escribe <see cref="BinaryWriter"/>. En el navegador va bastante más rápido que <see cref="BinaryReader"/>.</summary>
    private class Lector(byte[] datos, int i)
    {
        public int Numero()
        {
            int valor = 0, bits = 0;
            byte b;
            do
            {
                b = datos[i++];
                valor |= (b & 0x7F) << bits;
                bits += 7;
            } while (b >= 0x80);
            return valor;
        }

        public string Texto()
        {
            var largo = Numero();
            i += largo;
            return Encoding.UTF8.GetString(datos, i - largo, largo);
        }

        public float Decimal() => BitConverter.ToSingle(datos, (i += 4) - 4);

        public T[] Lista<T>(Func<T> leer)
        {
            var elementos = new T[Numero()];
            for (var j = 0; j < elementos.Length; j++) elementos[j] = leer();
            return elementos;
        }

        /// <summary>Se salta un bloque y devuelve cómo leerlo más tarde.</summary>
        public Func<T> Aparte<T>(Func<Lector, T> leer)
        {
            var largo = Numero();
            var desde = i;
            i += largo;
            return () => leer(new(datos, desde));
        }
    }
}
