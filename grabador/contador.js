import { DurableObject } from 'cloudflare:workers';
import { avanzar, leer } from './pasos.js';

// Renfe publica toda España: las estaciones de Cercanías Málaga empiezan así.
const DE_MALAGA = { emt: () => true, renfe: (p) => /^54[45]/.test(p.parada) };

/** Guarda por dónde y a qué hora ha pasado cada vehículo. Solo le llama el grabador, una vez por minuto y fuente. */
export class Contador extends DurableObject {
  constructor(ctx, env) {
    super(ctx, env);
    this.sql = ctx.storage.sql;
    // shortcut: un paso ocupa unos 30 bytes de texto; con 1 GB gratis por objeto, comprimir los días cerrados antes de un año.
    this.sql.exec(`
      CREATE TABLE IF NOT EXISTS pasos (minuto INTEGER, fuente TEXT, datos TEXT, PRIMARY KEY (minuto, fuente)) WITHOUT ROWID;
      CREATE TABLE IF NOT EXISTS cancelados (dia TEXT, fuente TEXT, viaje TEXT, PRIMARY KEY (dia, fuente, viaje)) WITHOUT ROWID;
      CREATE TABLE IF NOT EXISTS pendientes (fuente TEXT PRIMARY KEY, datos TEXT) WITHOUT ROWID;`);
  }

  /** @param mensajes Los de posiciones y predicciones, uno detrás de otro. @param ahora En segundos. */
  apuntar(fuente, mensajes, ahora) {
    const leido = leer(mensajes);
    leido.predicciones = leido.predicciones.filter(DE_MALAGA[fuente]);
    // Se guardan cada minuto porque Cloudflare puede reiniciar el objeto cuando quiera.
    const guardado = this.sql.exec('SELECT datos FROM pendientes WHERE fuente = ?', fuente).toArray()[0];
    const pendientes = new Map(guardado ? JSON.parse(guardado.datos) : []);
    const pasos = avanzar(pendientes, leido, ahora);
    this.ctx.storage.transactionSync(() => {
      this.sql.exec('INSERT OR REPLACE INTO pendientes VALUES (?, ?)', fuente, JSON.stringify([...pendientes]));
      if (pasos.length) this.sql.exec('INSERT OR REPLACE INTO pasos VALUES (?, ?, ?)', Math.floor(ahora / 60), fuente, pasos.map((p) => p.join(',')).join(';'));
      const dia = new Date(ahora * 1000).toISOString().slice(0, 10);
      // Renfe no dice de qué provincia es un viaje cancelado: se sabrá al cruzarlo con el horario.
      for (const viaje of leido.cancelados) this.sql.exec('INSERT OR IGNORE INTO cancelados VALUES (?, ?, ?)', dia, fuente, viaje);
    });
    return { pasos: pasos.length, pendientes: pendientes.size, cancelados: leido.cancelados.length };
  }
}
