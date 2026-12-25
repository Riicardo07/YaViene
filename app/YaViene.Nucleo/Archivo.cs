using System.IO.Compression;

namespace YaViene.Nucleo;

/// <summary>El archivo de horarios que descarga la aplicación. Cambiar el formato obliga a cambiar <see cref="Formato"/>.</summary>
public static class Archivo
{
    private const int Formato = 1;

    /// <param name="horarios">Los de un mismo operador, del más antiguo al más nuevo.</param>
    public static byte[] Escribir(IReadOnlyCollection<Horario> horarios)
    {
        var salida = new MemoryStream();
        using (var w = new BinaryWriter(new GZipStream(salida, CompressionLevel.SmallestSize)))
        {
            w.Write7BitEncodedInt(Formato);
            Lista(horarios, h =>
            {
                w.Write(h.Operador);
                w.Write(h.Huella);
                Lista(h.Paradas, p => { w.Write(p.Id); w.Write(p.Nombre); w.Write((float)p.Punto.Lat); w.Write((float)p.Punto.Lon); });
                Lista(h.Servicios, dias => Lista(dias.Order().ToList(), d => w.Write7BitEncodedInt(d.DayNumber)));
                Lista(h.Recorridos, r =>
                {
                    w.Write(r.Linea);
                    w.Write(r.Destino);
                    var antes = default(PasoRelativo);
                    Lista(r.Pasos, p =>
                    {
                        w.Write7BitEncodedInt(p.Parada);
                        w.Write7BitEncodedInt(p.Orden);
                        // Solo la diferencia con el paso anterior: números pequeños y repetidos, que se comprimen mucho mejor.
                        w.Write7BitEncodedInt(p.Llegada - antes.Salida);
                        w.Write7BitEncodedInt(p.Salida - p.Llegada);
                        antes = p;
                    });
                    Lista(r.Viajes, v => { w.Write(v.Id); w.Write7BitEncodedInt(v.Servicio); w.Write7BitEncodedInt(v.Inicio); w.Write(v.Bloque); });
                });
            });

            void Lista<T>(IReadOnlyCollection<T> elementos, Action<T> escribir)
            {
                w.Write7BitEncodedInt(elementos.Count);
                foreach (var e in elementos) escribir(e);
            }
        }
        return salida.ToArray();
    }

    public static Horario[] Leer(byte[] archivo)
    {
        // Primero se descomprime todo: en el navegador, pedirlo número a número tarda mucho más.
        var datos = new MemoryStream();
        using (var gzip = new GZipStream(new MemoryStream(archivo), CompressionMode.Decompress)) gzip.CopyTo(datos);
        datos.Position = 0;
        using var r = new BinaryReader(datos);
        if (r.Read7BitEncodedInt() is var formato && formato != Formato) throw new InvalidDataException($"formato {formato} desconocido");
        return Lista(() => new Horario(r.ReadString(), r.ReadString(),
            Lista(() => new Parada(r.ReadString(), r.ReadString(), new(r.ReadSingle(), r.ReadSingle()))),
            Lista(() => Lista(() => DateOnly.FromDayNumber(r.Read7BitEncodedInt())).ToHashSet()),
            Lista(() =>
            {
                var (linea, destino, hora) = (r.ReadString(), r.ReadString(), 0);
                return new Recorrido(linea, destino,
                    Lista(() =>
                    {
                        var (parada, orden) = (r.Read7BitEncodedInt(), r.Read7BitEncodedInt());
                        var llegada = hora + r.Read7BitEncodedInt();
                        hora = llegada + r.Read7BitEncodedInt();
                        return new PasoRelativo(parada, orden, llegada, hora);
                    }),
                    Lista(() => new Viaje(r.ReadString(), r.Read7BitEncodedInt(), r.Read7BitEncodedInt(), r.ReadString())));
            })));

        T[] Lista<T>(Func<T> leer)
        {
            var elementos = new T[r.Read7BitEncodedInt()];
            for (var i = 0; i < elementos.Length; i++) elementos[i] = leer();
            return elementos;
        }
    }
}
