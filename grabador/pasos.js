// Deduce por dónde ha pasado cada vehículo a partir de lo que publican los operadores (decisión 012).

/** Recorre los campos de un mensaje protobuf. Solo los tipos que usa GTFS-RT; una biblioteca gastaría bastante más CPU. */
function campos(b, desde, hasta, leer) {
  let i = desde;
  const numero = () => {
    let valor = 0, escala = 1, c;
    do {
      if (i >= hasta) throw new Error('mensaje cortado');
      c = b[i++];
      valor += (c & 127) * escala;
      escala *= 128;
    } while (c > 127);
    return valor;
  };
  while (i < hasta) {
    const clave = numero();
    const campo = Math.floor(clave / 8);
    switch (clave & 7) {
      case 0: leer(campo, numero()); break;
      case 1: i += 8; break;
      case 2: {
        const fin = numero() + i;
        if (fin > hasta) throw new Error('mensaje cortado');
        leer(campo, i, fin);
        i = fin;
        break;
      }
      case 5: i += 4; break;
      default: throw new Error('mensaje no válido');
    }
  }
}

const texto = new TextDecoder();
const CANCELADO = [3, 7]; // CANCELED y DELETED
const SIN_HORA = [1, 2]; // SKIPPED y NO_DATA

/** Lo que se necesita de un mensaje de posiciones, de predicciones o de ambos seguidos. */
export function leer(b) {
  const enMarcha = new Set();
  const cancelados = [];
  const predicciones = [];
  campos(b, 0, b.length, (n, i, f) => n === 2 && campos(b, i, f, (n, i, f) => {
    if (n !== 3 && n !== 4) return;
    const esVehiculo = n === 4;
    let viaje = '', relacion = 0;
    const paradas = [];
    campos(b, i, f, (n, i, f) => {
      if (n === 1) campos(b, i, f, (n, v, f) => {
        if (n === 1) viaje = texto.decode(b.subarray(v, f)).trim();
        if (n === 4) relacion = v;
      });
      if (n === 2 && !esVehiculo) {
        const p = { parada: '', hora: 0, relacion: 0 };
        let llegada = 0;
        campos(b, i, f, (n, v, f) => {
          // La EMT identifica la parada por su orden y Renfe por su código.
          if (n === 1) p.parada = String(v);
          if (n === 4 && p.parada === '') p.parada = texto.decode(b.subarray(v, f)).trim();
          if (n === 5) p.relacion = v;
          if (n === 2 || n === 3) campos(b, v, f, (m, hora) => {
            if (m !== 2) return;
            if (n === 2) llegada = hora; else p.hora = hora;
          });
        });
        p.hora ||= llegada;
        if (p.parada && p.hora && !SIN_HORA.includes(p.relacion)) paradas.push(p);
      }
    });
    if (!viaje) return;
    if (esVehiculo) enMarcha.add(viaje);
    else if (CANCELADO.includes(relacion)) cancelados.push(viaje);
    else for (const { parada, hora } of paradas) predicciones.push({ viaje, parada, hora });
  }));
  return { enMarcha, cancelados, predicciones };
}

const VIEJA = 60; // segundos: una predicción nueva con una hora ya pasada es de una parada que quedó atrás
const PASADA = 120; // sigue en la lista, pero su hora ya pasó
const PERDIDA = 180; // si se dejó de ver tanto antes de su hora, no sabemos cuándo pasó

/**
 * Un vehículo pasa por una parada a la última hora prevista antes de que esa parada desaparezca de la lista.
 * @param pendientes Map de «viaje|parada» a [hora prevista, última vez vista], en segundos. Se modifica.
 * @returns Los pasos que se dan por hechos: [viaje, parada, hora].
 */
export function avanzar(pendientes, { enMarcha, predicciones }, ahora) {
  for (const { viaje, parada, hora } of predicciones) {
    // Sin un vehículo haciendo el viaje, la predicción no la respalda nadie.
    if (!enMarcha.has(viaje)) continue;
    const clave = `${viaje}|${parada}`;
    if (hora >= ahora - VIEJA || pendientes.has(clave)) pendientes.set(clave, [hora, ahora]);
  }
  const pasos = [];
  for (const [clave, [hora, visto]] of pendientes) {
    // Si falta y aún no es su hora, puede ser una de las listas a medias de la EMT: se espera.
    if (visto === ahora ? hora >= ahora - PASADA : hora > ahora) continue;
    pendientes.delete(clave);
    const corte = clave.lastIndexOf('|');
    if (hora - visto <= PERDIDA) pasos.push([clave.slice(0, corte), clave.slice(corte + 1), hora]);
  }
  return pasos;
}
