import { test, mock } from 'node:test';
import { readFileSync } from 'node:fs';
import assert from 'node:assert/strict';
import { entregarHorarios, responder } from './puente.js';

let peticiones = 0;
let respuesta;
mock.method(console, 'error', () => {});
mock.method(globalThis, 'fetch', async () => {
  peticiones++;
  return respuesta();
});
const feed = () => new Response(new Uint8Array([0x0a, 7]));

test('une los dos mensajes y no vuelve a pedirlos en 20 segundos', async () => {
  respuesta = feed;
  const r = await responder('/vivo/emt', 1_000);
  assert.deepEqual([...new Uint8Array(await r.arrayBuffer())], [0x0a, 7, 0x0a, 7]);
  assert.equal((await responder('/vivo/emt', 20_000)).status, 200);
  assert.equal(peticiones, 2);
  await responder('/vivo/emt', 21_000);
  assert.equal(peticiones, 4);
});

test('si el operador falla, lo dice y vuelve a intentarlo en la siguiente petición', async () => {
  respuesta = () => new Response('{"Message":"An error has occurred."}');
  assert.equal((await responder('/vivo/renfe', 1_000)).status, 502);
  respuesta = feed;
  assert.equal((await responder('/vivo/renfe', 1_001)).status, 200);
});

test('solo entrega los operadores conocidos', async () => {
  for (const ruta of ['/', '/vivo/otro', '/vivo/toString', '/vivo/emt/x']) assert.equal((await responder(ruta)).status, 404);
});

test('entrega los horarios de GitHub, no los repite y, si falla, usa lo que tenga', async () => {
  const pedir = (ahora, headers = {}) => entregarHorarios(new Request('https://x/horarios3.bin', { headers }), { ASSETS: { fetch: async () => new Response('respaldo') } }, ahora);
  respuesta = () => new Response('Not Found', { status: 404 });
  const respaldo = await pedir(1_000);
  assert.equal(await respaldo.text(), 'respaldo');
  assert.equal(respaldo.headers.get('x-respaldo'), '1');

  respuesta = () => new Response('nuevos', { headers: { etag: '"a"' } });
  assert.equal(await (await pedir(2_000)).text(), 'nuevos');
  assert.equal((await pedir(3_000, { 'if-none-match': 'W/"a"' })).status, 304);

  respuesta = () => new Response('', { status: 500 });
  assert.equal(await (await pedir(9_000_000)).text(), 'nuevos');
});

// Lo que no esté en esa lista lo contesta Cloudflare con la página de la aplicación, sin pasar por el puente.
test('el tiempo real y los horarios pasan por el puente', () => {
  const { assets } = JSON.parse(readFileSync(new URL('wrangler.jsonc', import.meta.url), 'utf8').replace(/^\s*\/\/.*$/gm, ''));
  assert.deepEqual(assets.run_worker_first, ['/horarios3.bin', '/vivo/*']);
});
