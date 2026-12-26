namespace YaViene.Nucleo;

/// <summary>Un trozo de la ruta: en un vehículo o, si no hay <c>Operador</c>, a pie.</summary>
/// <param name="Paradas">De la de subida a la de bajada. Vacío si se va a pie.</param>
/// <param name="Desde">Nombre de donde empieza; vacío si es el origen.</param>
/// <param name="Hasta">Nombre de donde acaba; vacío si es el destino.</param>
public record Tramo(string Operador, string Linea, string Color, string Destino, Parada[] Paradas,
    string Desde, string Hasta, Punto De, Punto A, DateTimeOffset Sale, DateTimeOffset Llega)
{
    public bool APie => Operador == "";
}

public record Ruta(Tramo[] Tramos)
{
    public DateTimeOffset Sale => Tramos[0].Sale;
    public DateTimeOffset Llega => Tramos[^1].Llega;
    public TimeSpan Dura => Llega - Sale;
    public int Transbordos => Math.Max(0, Tramos.Count(t => !t.APie) - 1);
    public TimeSpan Andando => new(Tramos.Where(t => t.APie).Sum(t => (t.Llega - t.Sale).Ticks));
    public decimal? Precio { get; } = Tarifas.Precio(Tramos);
}

/// <summary>
/// Busca rutas por rondas (algoritmo RAPTOR): la ronda n encuentra lo más rápido con n vehículos.
/// Usa el horario oficial, y los caminos a pie son en línea recta más un 30 %.
/// shortcut: sin calles reales; un río o una autovía pueden alargar el paseo. Cuando haya un mapa de calles, sustituir <see cref="Andando"/>.
/// </summary>
public class Planificador(IReadOnlyList<Horario> horarios)
{
    private const int Vehiculos = 4, Nunca = int.MaxValue;
    private const double MetrosAlOrigen = 1_000, MetrosDeTransbordo = 350, MetrosPorSegundo = 1.25, Rodeo = 1.3;
    /// <summary>Para no recomendar un transbordo que se pierde por segundos.</summary>
    private const int Colchon = 60;
    private static readonly TimeSpan Ventana = TimeSpan.FromHours(8);
    private static readonly TimeSpan PaseoMaximo = TimeSpan.FromMinutes(40);

    private Parada[] paradas = [];
    private Dictionary<(string, string), int> numero = [];
    private (int Parada, int Segundos)[]?[] cercanas = [];

    /// <summary>Un recorrido con los viajes que salen dentro de la ventana, como segundos desde <c>Base</c>.</summary>
    private record Servicio(string Operador, Recorrido Recorrido, string Color, int[] Paradas, int[] Inicios);

    private static int Andando(Punto a, Punto b) => (int)(a.MetrosHasta(b) * Rodeo / MetrosPorSegundo);

    /// <summary>La primera es la más rápida y la segunda, la más barata; después, por hora. Vacío si no hay ninguna.</summary>
    /// <param name="llegando"><c>true</c> si <paramref name="hora"/> es la de llegada y no la de salida.</param>
    public IReadOnlyList<Ruta> Buscar(Punto origen, Punto destino, DateTimeOffset hora, bool llegando = false)
    {
        NumerarParadas();
        var servicios = Servicios(hora, llegando);
        var desde = Alrededor(llegando ? destino : origen);
        var hasta = Alrededor(llegando ? origen : destino);

        var rutas = Rondas(_ => true);
        // Prescindir de un operador descubre las opciones más baratas y las que evitan un transbordo.
        foreach (var operador in rutas.SelectMany(r => r.Tramos).Where(t => !t.APie).Select(t => t.Operador).Distinct().ToList())
            rutas.AddRange(Rondas(s => s.Operador != operador));
        if (rutas.Any(r => r.Tramos.Any(EsLaDelAeropuerto))) rutas.AddRange(Rondas(s => s is not { Operador: "emt", Recorrido.Linea: "A" }));

        var paseo = TimeSpan.FromSeconds(Andando(origen, destino));
        if (paseo <= PaseoMaximo)
            rutas.Add(new([new("", "", "", "", [], "", "", origen, destino, llegando ? hora - paseo : hora, llegando ? hora : hora + paseo)]));

        return Ordenar(rutas, llegando);

        static bool EsLaDelAeropuerto(Tramo t) => t is { Operador: "emt", Linea: "A" };

        List<Ruta> Rondas(Func<Servicio, bool> vale) => [.. Explorar([.. servicios.Where(vale)], desde, hasta, llegando)
            .Select(viajes => Montar(viajes, origen, destino, hora, llegando))];
    }

    private static List<Ruta> Ordenar(List<Ruta> rutas, bool llegando)
    {
        // Lo que importa es a qué hora llegas; si fijas la llegada, a qué hora tienes que salir.
        long Tarde(Ruta r) => llegando ? -r.Sale.Ticks : r.Llega.Ticks;
        // Una ruta sin precio puede ser peor que otra que cueste menos que el mínimo; si ninguna lo tiene, decide lo demás.
        static bool NoEsMasCara(Ruta a, Ruta b) => a.Precio is { } precio ? precio <= (b.Precio ?? Tarifas.MinimoDesconocido) : b.Precio is null;
        var utiles = rutas
            .DistinctBy(r => string.Join('|', r.Tramos.Where(t => !t.APie).Select(t => $"{t.Operador}{t.Linea}{t.Sale.Ticks}{t.Paradas[^1].Id}")))
            .Where(r => !rutas.Any(o => o != r && Tarde(o) <= Tarde(r) && NoEsMasCara(o, r) && o.Transbordos <= r.Transbordos && o.Andando <= r.Andando
                && (Tarde(o) < Tarde(r) || o.Precio < r.Precio || o.Transbordos < r.Transbordos || o.Andando < r.Andando)))
            .OrderBy(Tarde).ThenByDescending(r => r.Sale).ThenBy(r => r.Precio).ToList();
        if (utiles.MinBy(r => r.Precio ?? decimal.MaxValue) is { } barata && barata.Precio < utiles[0].Precio)
        {
            utiles.Remove(barata);
            utiles.Insert(1, barata);
        }
        return utiles;
    }

    private void NumerarParadas()
    {
        if (paradas.Length > 0) return;
        foreach (var h in horarios)
            foreach (var p in h.Paradas) numero.TryAdd((h.Operador, p.Id), numero.Count);
        paradas = new Parada[numero.Count];
        foreach (var h in horarios)
            foreach (var p in h.Paradas) paradas[numero[(h.Operador, p.Id)]] = p;
        cercanas = new (int, int)[]?[paradas.Length];
    }

    /// <summary>Paradas a las que se puede ir a pie, y lo que se tarda. Si no hay ninguna cerca, las tres más próximas.</summary>
    private (int Parada, int Segundos)[] Alrededor(Punto p, double metros = MetrosAlOrigen, int minimo = 3)
    {
        // Un grado de latitud son 111 km: descartar así evita casi todos los cálculos de distancia.
        var cerca = Enumerable.Range(0, paradas.Length).Where(i => Math.Abs(paradas[i].Punto.Lat - p.Lat) < metros / 111_000)
            .Where(i => paradas[i].Punto.MetrosHasta(p) <= metros).ToList();
        if (cerca.Count == 0) cerca = [.. Enumerable.Range(0, paradas.Length).OrderBy(i => paradas[i].Punto.MetrosHasta(p)).Take(minimo)];
        return [.. cerca.Select(i => (i, Andando(paradas[i].Punto, p)))];
    }

    /// <summary>
    /// Para buscar por hora de llegada se le da la vuelta a todo: las paradas en orden inverso y las horas en negativo.
    /// Así «salir lo más tarde posible» es el mismo problema que «llegar lo antes posible».
    /// </summary>
    private List<Servicio> Servicios(DateTimeOffset hora, bool alReves)
    {
        origenDeTiempos = hora;
        var dia = ProximasSalidas.DiaEnMalaga(hora);
        var porRecorrido = new Dictionary<Recorrido, (Horario Horario, List<int> Inicios)>(ReferenceEqualityComparer.Instance);
        foreach (var operador in horarios.Select(h => h.Operador).Distinct())
            foreach (var d in new[] { dia.AddDays(-1), dia, dia.AddDays(1) })
            {
                if (horarios.Para(operador, d) is not { } h) continue;
                var inicio = (int)(ProximasSalidas.InicioDelServicio(d) - hora).TotalSeconds;
                var circula = h.Servicios.Select(s => s.Contains(d)).ToArray();
                foreach (var r in h.Recorridos)
                    foreach (var v in r.Viajes)
                    {
                        if (!circula[v.Servicio]) continue;
                        var (sale, llega) = (inicio + v.Inicio, inicio + v.Inicio + r.Pasos[^1].Llegada);
                        if (alReves ? sale > 0 || llega < -Ventana.TotalSeconds : llega < 0 || sale > Ventana.TotalSeconds) continue;
                        if (!porRecorrido.TryGetValue(r, out var x)) porRecorrido[r] = x = (h, []);
                        x.Inicios.Add(alReves ? -sale : sale);
                    }
            }
        return [.. porRecorrido.Select(p =>
        {
            var (r, (h, inicios)) = (p.Key, p.Value);
            inicios.Sort();
            var ids = r.Pasos.Select(x => numero[(h.Operador, h.Paradas[x.Parada].Id)]).ToArray();
            if (alReves)
            {
                Array.Reverse(ids);
                r = r with { Pasos = [.. r.Pasos.Reverse().Select(x => x with { Llegada = -x.Salida, Salida = -x.Llegada, Subir = x.Bajar, Bajar = x.Subir })] };
            }
            return new Servicio(h.Operador, r, h.Colores.GetValueOrDefault(r.Linea, ""), ids, [.. inicios]);
        })];
    }

    private DateTimeOffset origenDeTiempos;

    /// <summary>Un viaje en un vehículo: dónde se sube y dónde se baja, como posiciones en el servicio.</summary>
    private record struct Trayecto(Servicio Servicio, int Viaje, int Sube, int Baja);

    /// <summary>Por cada número de vehículos que mejora la llegada, los trayectos que hay que hacer.</summary>
    private List<List<Trayecto>> Explorar(Servicio[] servicios, (int Parada, int Segundos)[] desde, (int Parada, int Segundos)[] hasta, bool alReves)
    {
        var pasan = servicios.SelectMany((s, i) => s.Paradas.Select((p, j) => (p, Pasa: (Servicio: i, Posicion: j)))).ToLookup(x => x.p, x => x.Pasa);
        var mejor = new int[paradas.Length];
        Array.Fill(mejor, Nunca);
        var antes = (int[])mejor.Clone();
        var alFinal = new Dictionary<int, int>();
        foreach (var (p, s) in hasta) alFinal[p] = s;

        var marcadas = new HashSet<int>();
        foreach (var (p, s) in desde) { antes[p] = mejor[p] = s; marcadas.Add(p); }

        var rondas = new List<(Trayecto?[] EnVehiculo, int[] APieDesde)>();
        var (llegada, soluciones) = (Nunca, new List<List<Trayecto>>());
        for (var ronda = 0; ronda < Vehiculos && marcadas.Count > 0; ronda++)
        {
            var (hora, enVehiculo, aPieDesde) = ((int[])antes.Clone(), new Trayecto?[paradas.Length], new int[paradas.Length]);
            Array.Fill(aPieDesde, -1);
            var porMirar = new Dictionary<int, int>();
            foreach (var p in marcadas)
                foreach (var (s, posicion) in pasan[p])
                    if (!porMirar.TryGetValue(s, out var primera) || posicion < primera) porMirar[s] = posicion;
            marcadas = [];

            var ultima = -1;
            foreach (var (numeroDeServicio, primera) in porMirar)
            {
                var s = servicios[numeroDeServicio];
                var pasos = s.Recorrido.Pasos;
                var (viaje, sube) = (-1, -1);
                for (var i = primera; i < s.Paradas.Length; i++)
                {
                    var p = s.Paradas[i];
                    if (viaje >= 0 && pasos[i].Bajar && s.Inicios[viaje] + pasos[i].Llegada is var t && t < Math.Min(mejor[p], llegada))
                    {
                        (mejor[p], hora[p], enVehiculo[p]) = (t, t, new(s, viaje, sube, i));
                        marcadas.Add(p);
                    }
                    if (antes[p] == Nunca || !pasos[i].Subir) continue;
                    var primero = Primero(s.Inicios, antes[p] + Colchon - pasos[i].Salida);
                    if (primero < s.Inicios.Length && (viaje < 0 || primero < viaje)) (viaje, sube) = (primero, i);
                }
            }

            foreach (var p in marcadas)
                if (alFinal.TryGetValue(p, out var andando) && hora[p] + andando < llegada) (llegada, ultima) = (hora[p] + andando, p);
            foreach (var p in marcadas.ToList())
                foreach (var (otra, segundos) in cercanas[p] ??= [.. Alrededor(paradas[p].Punto, MetrosDeTransbordo).Where(x => x.Parada != p)])
                    // Dos paseos seguidos no: se anda desde donde deja el vehículo.
                    if (enVehiculo[p] is { } v && v.Servicio.Inicios[v.Viaje] + v.Servicio.Recorrido.Pasos[v.Baja].Llegada + segundos is var t && t < Math.Min(mejor[otra], llegada))
                    {
                        (mejor[otra], hora[otra], aPieDesde[otra]) = (t, t, p);
                        marcadas.Add(otra);
                    }

            rondas.Add((enVehiculo, aPieDesde));
            antes = hora;
            if (ultima >= 0) soluciones.Add(Deshacer(rondas, ultima, alReves));
        }
        return soluciones;
    }

    /// <summary>El primer viaje que sale a esa hora o después.</summary>
    private static int Primero(int[] inicios, int hora)
    {
        var i = Array.BinarySearch(inicios, hora);
        if (i < 0) return ~i;
        while (i > 0 && inicios[i - 1] == hora) i--;
        return i;
    }

    private static List<Trayecto> Deshacer(List<(Trayecto?[] EnVehiculo, int[] APieDesde)> rondas, int parada, bool alReves)
    {
        var trayectos = new List<Trayecto>();
        for (var i = rondas.Count - 1; i >= 0; i--)
        {
            // Al destino se llega siempre en vehículo; a un transbordo puede llegarse andando desde otra parada.
            if (i < rondas.Count - 1 && rondas[i].APieDesde[parada] is >= 0 and var antes) parada = antes;
            if (rondas[i].EnVehiculo[parada] is not { } t) continue; // en esta ronda no mejoró: viene de una anterior
            trayectos.Add(t);
            parada = t.Servicio.Paradas[t.Sube];
        }
        if (!alReves) trayectos.Reverse();
        return trayectos;
    }

    private Ruta Montar(List<Trayecto> trayectos, Punto origen, Punto destino, DateTimeOffset hora, bool alReves)
    {
        if (!alReves) Apurar(trayectos);
        var tramos = new List<Tramo>();
        foreach (var t in trayectos)
        {
            var (inicio, pasos) = (t.Servicio.Inicios[t.Viaje], t.Servicio.Recorrido.Pasos);
            var (sale, llega) = alReves
                ? (-inicio - pasos[t.Baja].Llegada, -inicio - pasos[t.Sube].Salida)
                : (inicio + pasos[t.Sube].Salida, inicio + pasos[t.Baja].Llegada);
            var camino = t.Servicio.Paradas[t.Sube..(t.Baja + 1)].Select(p => paradas[p]).ToArray();
            if (alReves) Array.Reverse(camino);
            tramos.Add(new(t.Servicio.Operador, t.Servicio.Recorrido.Linea, t.Servicio.Color, t.Servicio.Recorrido.Destino, camino,
                camino[0].Nombre, camino[^1].Nombre, camino[0].Punto, camino[^1].Punto, Hora(sale), Hora(llega)));
        }

        var (primero, ultimo) = (tramos[0], tramos[^1]);
        for (var i = tramos.Count - 1; i > 0; i--)
            if (tramos[i - 1].Paradas[^1] != tramos[i].Paradas[0])
                tramos.Insert(i, APie(tramos[i - 1].Hasta, tramos[i].Desde, tramos[i - 1].A, tramos[i].De, tramos[i - 1].Llega));
        var acceso = Andando(origen, primero.De);
        tramos.Insert(0, APie("", primero.Desde, origen, primero.De, primero.Sale.AddSeconds(-acceso - Colchon)));
        tramos.Add(APie(ultimo.Hasta, "", ultimo.A, destino, ultimo.Llega));
        return new([.. tramos]);

        DateTimeOffset Hora(int segundos) => ProximasSalidas.HoraEnMalaga(origenDeTiempos.AddSeconds(segundos));

        static Tramo APie(string desde, string hasta, Punto de, Punto a, DateTimeOffset sale) =>
            new("", "", "", "", [], desde, hasta, de, a, sale, sale.AddSeconds(Andando(de, a)));
    }

    /// <summary>Retrasa los primeros vehículos todo lo posible: mejor esperar en casa que en un transbordo.</summary>
    private void Apurar(List<Trayecto> trayectos)
    {
        for (var i = trayectos.Count - 2; i >= 0; i--)
        {
            var (t, siguiente) = (trayectos[i], trayectos[i + 1]);
            var limite = siguiente.Servicio.Inicios[siguiente.Viaje] + siguiente.Servicio.Recorrido.Pasos[siguiente.Sube].Salida - Colchon
                - Andando(paradas[t.Servicio.Paradas[t.Baja]].Punto, paradas[siguiente.Servicio.Paradas[siguiente.Sube]].Punto);
            var ultimo = Primero(t.Servicio.Inicios, limite - t.Servicio.Recorrido.Pasos[t.Baja].Llegada + 1) - 1;
            if (ultimo > t.Viaje) trayectos[i] = t with { Viaje = ultimo };
        }
    }
}
