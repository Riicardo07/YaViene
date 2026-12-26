// Entrega a la aplicación lo que no puede leer por sí misma: el tiempo real de los operadores y los horarios de GitHub.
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

const HORARIOS = '/horarios3.bin';
const URL_HORARIOS = `https://github.com/Riicardo07/YaViene/releases/download/horarios${HORARIOS}`;
const HORARIOS_MS = 10 * 60_000;
let horarios;

/** Los que deja cada día la tarea de GitHub (decisión 008). Si no responde, los que se publicaron con la aplicación. */
export async function entregarHorarios(peticion, env, ahora = Date.now()) {
  if (!(ahora - horarios?.hora < HORARIOS_MS)) {
    try {
      const r = await fetch(URL_HORARIOS, { signal: AbortSignal.timeout(LIMITE_MS) });
      if (!r.ok) throw new Error(`HTTP ${r.status}`);
      horarios = { hora: ahora, etag: r.headers.get('etag'), cuerpo: await r.arrayBuffer() };
    } catch (error) {
      console.error(`horarios: ${error}`);
      // Unos de hace un rato siguen siendo mejores que los de la última publicación.
      if (!horarios) {
        const r = await env.ASSETS.fetch(peticion);
        const respaldo = new Response(r.body, r);
        respaldo.headers.set('x-respaldo', '1');
        return respaldo;
      }
    }
  }
  const headers = { 'cache-control': 'public, max-age=0, must-revalidate' };
  if (horarios.etag) headers.etag = horarios.etag;
  // Cloudflare marca como débil (W/) la etiqueta de lo que comprime.
  const tiene = peticion.headers.get('if-none-match')?.replace(/^W\//, '');
  if (tiene && tiene === horarios.etag?.replace(/^W\//, '')) return new Response(null, { status: 304, headers });
  return new Response(horarios.cuerpo, { headers: { ...headers, 'content-type': 'application/octet-stream' } });
}

export default {
  fetch(peticion, env) {
    const { pathname } = new URL(peticion.url);
    return pathname === HORARIOS ? entregarHorarios(peticion, env) : responder(pathname);
  },
};
