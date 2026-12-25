// Entrega a la aplicación lo último que publica cada operador: sus servidores no dejan que lo lea una web.
const FUENTES = {
  emt: [
    'https://gtfs.emtmalaga.es/GTFSRTapi/api/tripupdate',
    'https://gtfs.emtmalaga.es/GTFSRTapi/api/vehicleposition',
  ],
  renfe: [
    'https://gtfsrt.renfe.com/trip_updates.pb',
    'https://gtfsrt.renfe.com/vehicle_positions.pb',
  ],
};
const DURA_MS = 20_000;
const LIMITE_MS = 8_000;

async function descargar(url) {
  const r = await fetch(url, { signal: AbortSignal.timeout(LIMITE_MS) });
  const bytes = new Uint8Array(await r.arrayBuffer());
  // Todo mensaje GTFS-RT empieza por 0x0A. La EMT a veces devuelve un JSON de error.
  if (!r.ok || bytes[0] !== 0x0a) throw new Error(`${url}: HTTP ${r.status}, ${bytes.length} bytes`);
  return bytes;
}

// shortcut: cada copia del Worker guarda lo suyo; si los operadores reciben demasiadas peticiones, usar la caché de Cloudflare.
const guardado = {};

export async function responder(ruta, ahora = Date.now()) {
  const fuente = ruta.match(/^\/vivo\/(\w+)$/)?.[1];
  if (!Object.hasOwn(FUENTES, fuente ?? '')) return new Response('No existe', { status: 404 });
  if (!(ahora - guardado[fuente]?.hora < DURA_MS)) {
    try {
      const partes = await Promise.all(FUENTES[fuente].map(descargar));
      // En protobuf, un mensaje detrás de otro equivale a uno con las listas de ambos.
      guardado[fuente] = { hora: ahora, cuerpo: await new Blob(partes).arrayBuffer() };
    } catch (error) {
      console.error(`${fuente}: ${error}`);
      return new Response('El operador no responde', { status: 502 });
    }
  }
  return new Response(guardado[fuente].cuerpo, {
    headers: { 'content-type': 'application/x-protobuf', 'cache-control': 'no-store' },
  });
}

export default {
  fetch: (peticion) => responder(new URL(peticion.url).pathname),
};
