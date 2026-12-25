// Comprueba si EMT y Renfe responden a peticiones hechas desde los servidores de Cloudflare.
const FUENTES = [
  'https://gtfs.emtmalaga.es/GTFSRTapi/api/vehicleposition',
  'https://gtfs.emtmalaga.es/GTFSRTapi/api/tripupdate',
  'https://gtfsrt.renfe.com/vehicle_positions.pb',
  'https://gtfsrt.renfe.com/trip_updates.pb',
];

async function probar(url) {
  const inicio = Date.now();
  try {
    const r = await fetch(url, { signal: AbortSignal.timeout(9000) });
    const bytes = new Uint8Array(await r.arrayBuffer());
    // Todo mensaje GTFS-RT empieza por el campo 1 (byte 0x0A); un JSON o HTML de error, no.
    return { url, ok: r.ok && bytes[0] === 0x0a, estado: r.status, bytes: bytes.length, ms: Date.now() - inicio };
  } catch (e) {
    return { url, ok: false, error: String(e), ms: Date.now() - inicio };
  }
}

export default {
  async fetch(request) {
    return Response.json({ centro: request.cf?.colo, resultados: await Promise.all(FUENTES.map(probar)) });
  },
};
