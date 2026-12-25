// Mide cada cuánto cambian de verdad las fuentes de tiempo real y guarda las capturas.
// Uso: node medir-tiempo-real.mjs [minutos=10] [segundos entre peticiones=10]
import { createHash } from 'node:crypto';
import { mkdirSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import bindings from 'gtfs-realtime-bindings';

const { FeedMessage } = bindings.transit_realtime;
const minutos = Number(process.argv[2] ?? 10);
const segundos = Number(process.argv[3] ?? 10);
if (!(minutos > 0) || !(segundos >= 5)) throw new Error('minutos > 0 y segundos >= 5');

const EMT = 'https://gtfs.emtmalaga.es/GTFSRTapi/api/';
const RENFE = 'https://gtfsrt.renfe.com/';
const FUENTES = {
  'emt-posiciones': EMT + 'vehicleposition',
  'emt-viajes': EMT + 'tripupdate',
  'emt-avisos': EMT + 'alert',
  'emt-csv': 'https://datosabiertos.malaga.eu/recursos/transporte/EMT/EMTlineasUbicaciones/lineasyubicaciones.csv',
  'renfe-posiciones': RENFE + 'vehicle_positions.pb',
  'renfe-viajes': RENFE + 'trip_updates.pb',
  'renfe-avisos': RENFE + 'alerts.pb',
};

const carpeta = fileURLToPath(new URL(`../../datos/capturas/${Date.now()}/`, import.meta.url));
mkdirSync(carpeta, { recursive: true });
const medidas = Object.fromEntries(Object.keys(FUENTES).map(f => [f, { peticiones: 0, fallos: 0, cambios: [], latencias: [] }]));

// La cabecera del GTFS-RT cambia en cada petición aunque los datos sean los mismos: se compara solo el contenido.
// En los viajes de la EMT, `timestamp` también es la hora de la petición, así que se descarta.
function huella(fuente, bytes) {
  let contenido = bytes;
  if (!fuente.endsWith('csv')) {
    const { entity } = FeedMessage.decode(bytes);
    for (const e of entity) if (e.tripUpdate) e.tripUpdate.timestamp = null;
    contenido = JSON.stringify(entity);
  }
  return createHash('sha256').update(contenido).digest('hex');
}

async function pedir(fuente) {
  const m = medidas[fuente];
  const inicio = Date.now();
  m.peticiones++;
  try {
    const r = await fetch(FUENTES[fuente], { signal: AbortSignal.timeout(9000) });
    if (!r.ok) throw new Error(`HTTP ${r.status}`);
    const bytes = new Uint8Array(await r.arrayBuffer());
    const h = huella(fuente, bytes);
    m.latencias.push(Date.now() - inicio);
    if (h === m.ultima) return;
    m.ultima = h;
    m.cambios.push(inicio);
    writeFileSync(`${carpeta}${fuente}-${inicio}.${fuente.endsWith('csv') ? 'csv' : 'pb'}`, bytes);
  } catch (e) {
    m.fallos++;
    console.error(new Date().toISOString(), fuente, e.message);
  }
}

const mediana = xs => [...xs].sort((a, b) => a - b)[Math.floor((xs.length - 1) / 2)];
const fin = Date.now() + minutos * 60_000;
while (Date.now() < fin) {
  const siguiente = Date.now() + segundos * 1000;
  await Promise.all(Object.keys(FUENTES).map(pedir));
  await new Promise(ok => setTimeout(ok, Math.max(0, siguiente - Date.now())));
}

console.table(Object.fromEntries(Object.entries(medidas).map(([f, m]) => {
  const intervalos = m.cambios.slice(1).map((t, i) => Math.round((t - m.cambios[i]) / 1000));
  return [f, {
    peticiones: m.peticiones, fallos: m.fallos, cambios: intervalos.length,
    'mediana s entre cambios': mediana(intervalos), 'máx s entre cambios': intervalos.length ? Math.max(...intervalos) : undefined,
    'latencia mediana ms': mediana(m.latencias),
  }];
})));
console.log('Capturas en', carpeta);
