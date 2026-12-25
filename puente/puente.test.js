import { test, mock } from 'node:test';
import assert from 'node:assert/strict';
import { responder } from './puente.js';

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
