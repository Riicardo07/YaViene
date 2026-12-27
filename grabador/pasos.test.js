import { test } from 'node:test';
import assert from 'node:assert/strict';
import { avanzar, leer } from './pasos.js';

const T = 1_800_000_000;
const lista = (...predicciones) => ({ enMarcha: new Set(['V']), predicciones: predicciones.map(([parada, hora, viaje = 'V']) => ({ viaje, parada, hora })) });

test('el paso es la última hora prevista antes de que la parada desaparezca', () => {
  const p = new Map();
  assert.deepEqual(avanzar(p, lista(['1', T + 90], ['5', T + 300]), T), []);
  assert.deepEqual(avanzar(p, lista(['1', T + 70], ['5', T + 280]), T + 60), []);
  assert.deepEqual(avanzar(p, lista(['5', T + 290]), T + 120), [['V', '1', T + 70]]);
  assert.deepEqual([...p.keys()], ['V|5']);
});

test('una lista a medias no hace pasar al bus antes de tiempo', () => {
  const p = new Map();
  avanzar(p, lista(['5', T + 170]), T);
  assert.deepEqual(avanzar(p, lista(), T + 60), []);
  avanzar(p, lista(['5', T + 200]), T + 120);
  assert.deepEqual(avanzar(p, lista(), T + 240), [['V', '5', T + 200]]);
});

test('si se deja de ver mucho antes de su hora, no se inventa el paso', () => {
  const p = new Map();
  avanzar(p, lista(['5', T + 600]), T);
  assert.deepEqual(avanzar(p, lista(), T + 660), []);
  assert.equal(p.size, 0);
});

test('una parada ya pasada que sigue en la lista se cuenta una sola vez', () => {
  const p = new Map();
  avanzar(p, lista(['1', T]), T);
  const pasos = [1, 2, 3, 4, 5].flatMap((m) => avanzar(p, lista(['1', T]), T + m * 60));
  assert.deepEqual(pasos, [['V', '1', T]]);
});

test('sin un vehículo haciendo el viaje, la predicción no cuenta', () => {
  const p = new Map();
  avanzar(p, lista(['1', T + 60, 'siguiente']), T);
  assert.equal(p.size, 0);
});

// Un mensaje mínimo, escrito a mano: [campo, número | texto | lista de campos]
const num = (n) => { const r = []; do { r.push(n % 128 + (n > 127 ? 128 : 0)); n = Math.floor(n / 128); } while (n); return r; };
const pb = (...cs) => cs.flatMap(([n, v]) => {
  if (typeof v === 'number') return [...num(n * 8), ...num(v)];
  const b = typeof v === 'string' ? [...Buffer.from(v)] : pb(...v);
  return [...num(n * 8 + 2), ...num(b.length), ...b];
});
const viaje = (id, relacion = 0) => [1, [[1, id], [4, relacion]]];

test('lee posiciones y predicciones juntas, con la parada de la EMT y la de Renfe', () => {
  const b = new Uint8Array(pb(
    [1, [[1, '2.0']]],
    [2, [[1, 'a'], [4, [viaje('V')]]]],
    [2, [[1, 'b'], [3, [viaje('V'), [2, [[1, 7], [2, [[2, T]]], [3, [[2, T + 20]]]]], [2, [[1, 8], [2, [[2, T]]], [5, 1]]]]]]],
    [2, [[1, 'c'], [3, [viaje('R  '), [2, [[2, [[2, T]]], [4, '54517']]]]]]],
    [2, [[1, 'd'], [3, [viaje('X', 3)]]]],
  ));
  assert.deepEqual(leer(b), {
    enMarcha: new Set(['V']),
    cancelados: ['X'],
    predicciones: [{ viaje: 'V', parada: '7', hora: T + 20 }, { viaje: 'R', parada: '54517', hora: T }],
  });
  assert.throws(() => leer(b.subarray(0, b.length - 3)), /cortado/);
});
