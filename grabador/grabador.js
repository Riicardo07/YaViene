import { createHash } from 'node:crypto';
import { gzipSync } from 'node:zlib';
import { AwsClient } from 'aws4fetch';

const FUENTES = {
  emt: {
    aviso: 'AVISO_EMT',
    feeds: {
      posiciones: 'https://gtfs.emtmalaga.es/GTFSRTapi/api/vehicleposition',
      predicciones: 'https://gtfs.emtmalaga.es/GTFSRTapi/api/tripupdate',
    },
  },
  renfe: {
    aviso: 'AVISO_RENFE',
    feeds: {
      posiciones: 'https://gtfsrt.renfe.com/vehicle_positions.pb',
      predicciones: 'https://gtfsrt.renfe.com/trip_updates.pb',
    },
  },
};

// Intentos a los 0, 3 y 10 segundos. Workers gratuito permite 50 peticiones por ejecución:
// en el peor caso son 12 descargas, 12 escrituras y 2 avisos.
const ESPERAS = [3000, 7000];
const LIMITE_MS = 10_000;

async function conReintentos(tarea, esperas) {
  for (let i = 0; ; i++) {
    try {
      return await tarea();
    } catch (error) {
      if (i === esperas.length) throw error;
      await new Promise((r) => setTimeout(r, esperas[i]));
    }
  }
}

async function descargar(url) {
  const r = await fetch(url, { signal: AbortSignal.timeout(LIMITE_MS) });
  const bytes = new Uint8Array(await r.arrayBuffer());
  // Todo mensaje GTFS-RT empieza por 0x0A. La EMT a veces devuelve un JSON de error.
  if (!r.ok || bytes[0] !== 0x0a) throw new Error(`respuesta no válida: HTTP ${r.status}, ${bytes.length} bytes`);
  return { bytes, recibido: new Date() };
}

async function grabarFeed(fuente, feed, url, env, s3, esperas, descargados) {
  const { bytes, recibido } = await conReintentos(() => descargar(url), esperas);
  descargados.push(bytes);
  // Nivel 1: ocupa un 15 % más que el normal, pero gasta un tercio de CPU (el límite gratuito es 10 ms).
  const body = gzipSync(bytes, { level: 1 });
  const huella = createHash('md5').update(body).digest('hex');
  // Hora UTC de recepción: 2026-12-24T16:20:03 -> 2026-12-24/162003
  const [dia, hora] = recibido.toISOString().slice(0, 19).split('T');
  const destino = `${env.S3_ENDPOINT}/${env.S3_BUCKET}/originales/${fuente}/${feed}/${dia}/${hora.replaceAll(':', '')}.pb.gz`;
  await conReintentos(async () => {
    const r = await s3.fetch(destino, { method: 'PUT', body, signal: AbortSignal.timeout(LIMITE_MS) });
    if (!r.ok) throw new Error(`no se pudo guardar: HTTP ${r.status}`);
    // El almacén devuelve la huella de lo que ha recibido: si no es la nuestra, se guardó mal.
    if (r.headers.get('etag')?.replaceAll('"', '') !== huella) throw new Error('guardado con contenido distinto');
  }, esperas);
}

/** Pasa lo descargado al contador (decisión 012). Si falla, la grabación sigue: con los originales se puede rehacer. */
async function contar(fuente, descargados, env) {
  try {
    const mensajes = new Uint8Array(await new Blob(descargados).arrayBuffer());
    const contador = env.CONTADOR.get(env.CONTADOR.idFromName('pasos'));
    console.log(`${fuente}: ${JSON.stringify(await contador.apuntar(fuente, mensajes, Math.floor(Date.now() / 1000)))}`);
  } catch (error) {
    console.error(`${fuente}: contador: ${error}`);
  }
}

async function grabarFuente(fuente, { feeds, aviso }, env, s3, esperas) {
  const nombres = Object.keys(feeds);
  const descargados = [];
  const resultados = await Promise.allSettled(
    nombres.map((feed) => grabarFeed(fuente, feed, feeds[feed], env, s3, esperas, descargados)),
  );
  let completa = true;
  resultados.forEach((r, i) => {
    if (r.status === 'fulfilled') return;
    completa = false;
    console.error(`${fuente}/${nombres[i]}: ${r.reason}`);
  });
  // Sin esta señal durante 10 minutos, Healthchecks.io envía el correo.
  if (completa) {
    await fetch(env[aviso], { signal: AbortSignal.timeout(LIMITE_MS) }).catch(() => console.error(`${fuente}: aviso no enviado`));
  }
  // Con solo uno de los dos no se sabe qué vehículos respaldan las predicciones.
  if (descargados.length === nombres.length) await contar(fuente, descargados, env);
}

// Se reutiliza entre ejecuciones porque guarda la clave de firma ya calculada.
let s3;

export async function grabarMinuto(env, esperas = ESPERAS) {
  s3 ??= new AwsClient({
    accessKeyId: env.S3_ACCESS_KEY_ID,
    secretAccessKey: env.S3_SECRET_ACCESS_KEY,
    region: env.S3_REGION,
    service: 's3',
    retries: 0, // los reintentos los cuenta conReintentos
  });
  await Promise.all(Object.entries(FUENTES).map(([nombre, f]) => grabarFuente(nombre, f, env, s3, esperas)));
}

export default {
  scheduled: (_evento, env) => grabarMinuto(env),
};
