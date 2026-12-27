import { test, beforeEach, mock } from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { gunzipSync } from 'node:zlib';
import { grabarMinuto } from './grabador.js';

const ENV = {
  S3_ENDPOINT: 'https://s3.test', S3_REGION: 'eu-central-1', S3_BUCKET: 'cubo',
  S3_ACCESS_KEY_ID: 'id', S3_SECRET_ACCESS_KEY: 'clave',
  AVISO_EMT: 'https://aviso.test/emt', AVISO_RENFE: 'https://aviso.test/renfe',
};
const FEED = new Uint8Array([0x0a, 1, 2, 3]);
const md5 = (b) => createHash('md5').update(b).digest('hex');
const bien = (p) => new Response(FEED, { headers: { etag: `"${md5(p.cuerpo)}"` } });
const errorEmt = () => new Response('{"Message":"An error has occurred."}');

let peticiones, responder, contadas;
ENV.CONTADOR = { idFromName: (n) => n, get: () => ({ apuntar: async (...a) => { contadas.push(a); } }) };
beforeEach(() => {
  peticiones = [];
  contadas = [];
  mock.method(console, 'log', () => {});
  mock.method(console, 'error', () => {});
  mock.method(globalThis, 'fetch', async (entrada, init) => {
    const r = new Request(entrada, init);
    const p = { url: r.url, metodo: r.method, firma: r.headers.get('authorization'), cuerpo: Buffer.from(await r.arrayBuffer()) };
    peticiones.push(p);
    return responder(p);
  });
});
const a = (texto) => peticiones.filter((p) => p.url.includes(texto));
const guardados = () => peticiones.filter((p) => p.metodo === 'PUT');

test('guarda los cuatro feeds comprimidos, firmados y con la hora, y avisa por fuente', async () => {
  responder = bien;
  await grabarMinuto(ENV, [0, 0]);
  assert.equal(guardados().length, 4);
  for (const p of guardados()) {
    assert.match(p.url, /^https:\/\/s3\.test\/cubo\/originales\/(emt|renfe)\/(posiciones|predicciones)\/\d{4}-\d\d-\d\d\/\d{6}\.pb\.gz$/);
    assert.match(p.firma, /^AWS4-HMAC-SHA256 /);
    assert.deepEqual(new Uint8Array(gunzipSync(p.cuerpo)), FEED);
  }
  assert.equal(a('aviso.test').length, 2);
});

test('si la EMT falla siempre, hace 3 intentos y guarda Renfe', async () => {
  responder = (p) => (p.url.includes('emtmalaga') ? errorEmt() : bien(p));
  await grabarMinuto(ENV, [0, 0]);
  assert.equal(a('vehicleposition').length, 3);
  assert.equal(guardados().length, 2);
  assert.ok(guardados().every((p) => p.url.includes('/renfe/')));
  assert.deepEqual(a('aviso.test').map((p) => p.url), [ENV.AVISO_RENFE]);
});

test('un fallo puntual se recupera al reintentar', async () => {
  let fallos = 1;
  responder = (p) => (p.url.includes('tripupdate') && fallos-- > 0 ? new Response('', { status: 500 }) : bien(p));
  await grabarMinuto(ENV, [0, 0]);
  assert.equal(guardados().length, 4);
  assert.equal(a('aviso.test').length, 2);
});

test('si no se puede guardar, no avisa de que todo va bien', async () => {
  responder = (p) => (p.metodo === 'PUT' ? new Response('', { status: 403 }) : bien(p));
  await grabarMinuto(ENV, [0, 0]);
  assert.equal(guardados().length, 12);
  assert.equal(a('aviso.test').length, 0);
});

test('si el almacén guarda otra cosa, reintenta y no avisa', async () => {
  responder = (p) => (p.url.includes('/emt/posiciones/') ? new Response('', { headers: { etag: '"otra"' } }) : bien(p));
  await grabarMinuto(ENV, [0, 0]);
  assert.equal(a('/emt/posiciones/').length, 3);
  assert.deepEqual(a('aviso.test').map((p) => p.url), [ENV.AVISO_RENFE]);
});

test('pasa al contador los dos mensajes de cada fuente, aunque Neon falle', async () => {
  responder = (p) => (p.metodo === 'PUT' ? new Response('', { status: 403 }) : bien(p));
  await grabarMinuto(ENV, [0, 0]);
  assert.deepEqual(contadas.map(([fuente, mensajes]) => [fuente, mensajes.length]).sort(), [['emt', 8], ['renfe', 8]]);
});

test('un fallo del contador no afecta a la grabación', async () => {
  responder = bien;
  const sinContador = { ...ENV, CONTADOR: { idFromName: () => { throw new Error('límite diario'); } } };
  await grabarMinuto(sinContador, [0, 0]);
  assert.equal(guardados().length, 4);
  assert.equal(a('aviso.test').length, 2);
});
