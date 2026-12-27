// Lo que el navegador solo deja hacer desde JavaScript: guardar ajustes, saber dónde estás y dibujar el mapa.
const CLAVE = 'yaviene';

export const leer = () => localStorage.getItem(CLAVE);

export function guardar(json) {
  localStorage.setItem(CLAVE, json);
  window.aplicarAspecto();
}

export const visible = () => !document.hidden;

/** Sin `pedir`, solo responde si ya se había dado permiso: así no aparece la pregunta del navegador sin venir a cuento. */
export async function ubicacion(pedir) {
  if (!navigator.geolocation) return { error: 'Este navegador no permite saber dónde estás.' };
  if (!pedir) {
    const permiso = await navigator.permissions?.query({ name: 'geolocation' }).catch(() => null);
    if (permiso?.state !== 'granted') return {};
  }
  return new Promise((listo) => navigator.geolocation.getCurrentPosition(
    ({ coords }) => listo({ lat: coords.latitude, lon: coords.longitude }),
    (e) => listo({ error: e.code === 1 ? 'No has dado permiso para usar tu ubicación. Puedes cambiarlo en los ajustes del navegador.' : 'No se ha podido saber dónde estás. Prueba otra vez.' }),
    { enableHighAccuracy: true, timeout: 10_000, maximumAge: 30_000 },
  ));
}

/** Sitios de la provincia por su nombre. Photon recibe solo el texto, nunca la ubicación. */
export async function buscarSitios(texto) {
  const url = `https://photon.komoot.io/api/?limit=6&lat=36.72&lon=-4.42&bbox=-5.65,36.3,-3.75,37.3&q=${encodeURIComponent(texto)}`;
  const r = await fetch(url, { signal: AbortSignal.timeout(6000) });
  if (!r.ok) throw new Error(`Photon: HTTP ${r.status}`);
  return (await r.json()).features
    .filter((f) => !['bus_stop', 'platform', 'stop'].includes(f.properties.osm_value))
    .map(({ properties: p, geometry: { coordinates: [lon, lat] } }) => {
      const calle = [p.street, p.housenumber].filter(Boolean).join(' ');
      const nombre = p.name ?? calle;
      return { nombre, detalle: [...new Set([p.name && calle, p.district, p.city])].filter((x) => x && x !== nombre).join(', '), lat, lon };
    })
    .filter((s) => s.nombre);
}

let biblioteca;
function cargarMapa() {
  if (!document.querySelector('link[href*="maplibre"]')) {
    document.head.append(Object.assign(document.createElement('link'), { rel: 'stylesheet', href: 'lib/maplibre/maplibre-gl.css' }));
  }
  return biblioteca ??= import('../lib/maplibre/maplibre-gl.mjs').catch((e) => { biblioteca = undefined; throw e; });
}

const oscuro = () => document.documentElement.dataset.modo === 'oscuro';
const token = (nombre) => getComputedStyle(document.documentElement).getPropertyValue(nombre).trim();
const punto = (lat, lon, properties = {}) => ({ type: 'Feature', properties, geometry: { type: 'Point', coordinates: [lon, lat] } });
const coleccion = (features) => ({ type: 'FeatureCollection', features });

/** Las calles las pone OpenFreeMap. Si no responde, un fondo liso: las paradas y las rutas son nuestras y se dibujan igual. */
async function fondo() {
  try {
    const r = await fetch(`https://tiles.openfreemap.org/styles/${oscuro() ? 'dark' : 'positron'}`, { signal: AbortSignal.timeout(6000) });
    if (!r.ok) throw new Error(`OpenFreeMap: HTTP ${r.status}`);
    return await r.json();
  } catch {
    return { version: 8, sources: {}, layers: [{ id: 'liso', type: 'background', paint: { 'background-color': token('--fondo') } }] };
  }
}

async function nuevoMapa(elemento, opciones) {
  const [{ Map: Mapa, NavigationControl }, style] = await Promise.all([cargarMapa(), fondo()]);
  const mapa = new Mapa({
    container: elemento,
    style,
    attributionControl: { compact: true },
    dragRotate: false,
    pitchWithRotate: false,
    ...opciones,
  });
  mapa.touchZoomRotate.disableRotation();
  mapa.addControl(new NavigationControl({ showCompass: false }), 'top-right');
  await new Promise((listo, fallo) => {
    mapa.once('load', listo);
    setTimeout(() => fallo(new Error('el mapa no ha cargado')), 15_000);
  });
  return mapa;
}

/** El mapa con todas las paradas. Avisa a la página con `ElegirParada` y `ElegirPunto`. */
export async function mapaDeParadas(elemento, pagina, paradas, centro) {
  const mapa = await nuevoMapa(elemento, { center: [centro.lon, centro.lat], zoom: centro.zoom });
  if (!elemento.isConnected) { mapa.remove(); return null; }
  const { Marker } = await cargarMapa();
  mapa.addSource('paradas', { type: 'geojson', data: coleccion(paradas.map((p) => punto(p.lat, p.lon, p))) });
  const color = ['match', ['get', 'operador'], 'metro', token('--metro'), 'renfe', token('--renfe'), 'consorcio', token('--consorcio'), token('--emt')];
  const pequena = ['in', ['get', 'operador'], ['literal', ['emt', 'consorcio']]]; // las de bus son muchas
  mapa.addLayer({
    id: 'paradas', type: 'circle', source: 'paradas',
    layout: { 'circle-sort-key': ['case', pequena, 0, 1] },
    paint: {
      'circle-color': color,
      'circle-stroke-color': token('--superficie'),
      'circle-stroke-width': ['interpolate', ['linear'], ['zoom'], 11, 0.5, 15, 2],
      'circle-radius': ['interpolate', ['linear'], ['zoom'], 10, ['case', pequena, 1.5, 4], 14, ['case', pequena, 5, 9], 17, ['case', pequena, 10, 14]],
    },
  });
  const sinFondo = !mapa.getStyle().glyphs; // las letras también son de OpenFreeMap
  if (!sinFondo) mapa.addLayer({
    id: 'nombres', type: 'symbol', source: 'paradas', minzoom: 12,
    filter: ['step', ['zoom'], ['!', pequena], 15, true],
    layout: { 'text-field': ['get', 'nombre'], 'text-font': ['Noto Sans Regular'], 'text-size': 12, 'text-offset': [0, 1.2], 'text-anchor': 'top', 'text-max-width': 9 },
    paint: { 'text-color': token('--tinta'), 'text-halo-color': token('--superficie'), 'text-halo-width': 1.5 },
  });

  let yo;
  let elegido;
  const marcar = (lat, lon) => {
    elegido?.remove();
    elegido = lat === undefined ? undefined : new Marker({ color: token('--marca') }).setLngLat([lon, lat]).addTo(mapa);
  };
  mapa.on('click', ({ point: { x, y }, lngLat }) => {
    // Un dedo no acierta en un círculo de 5 píxeles: vale lo que haya alrededor, y gana lo más cercano.
    const cerca = mapa.queryRenderedFeatures([[x - 14, y - 14], [x + 14, y + 14]], { layers: ['paradas'] });
    const distancia = (f) => { const p = mapa.project(f.geometry.coordinates); return Math.hypot(p.x - x, p.y - y); };
    const parada = cerca.sort((a, b) => distancia(a) - distancia(b))[0];
    if (parada) {
      const [lon, lat] = parada.geometry.coordinates;
      marcar(lat, lon);
      pagina.invokeMethodAsync('ElegirParada', parada.properties.operador, parada.properties.id);
    } else {
      marcar(lngLat.lat, lngLat.lng);
      pagina.invokeMethodAsync('ElegirPunto', lngLat.lat, lngLat.lng);
    }
  });
  return {
    sinFondo,
    irA(lat, lon) {
      yo?.remove();
      const e = Object.assign(document.createElement('div'), { className: 'yo' });
      e.setAttribute('aria-label', 'Estás aquí');
      yo = new Marker({ element: e }).setLngLat([lon, lat]).addTo(mapa);
      mapa.easeTo({ center: [lon, lat], zoom: Math.max(mapa.getZoom(), 15.5) });
    },
    quitarMarca: () => marcar(),
    quitar: () => mapa.remove(),
  };
}

/** El mapa de una ruta. `tramos`: { color, pie, puntos: [[lon, lat], …] } */
export async function mapaDeRuta(elemento, tramos) {
  const { LngLatBounds, Marker } = await cargarMapa();
  const limites = tramos.flatMap((t) => t.puntos).reduce((l, p) => l.extend(p), new LngLatBounds());
  const mapa = await nuevoMapa(elemento, { bounds: limites, fitBoundsOptions: { padding: 36, maxZoom: 16 }, cooperativeGestures: true, locale: {
    'CooperativeGesturesHandler.WindowsHelpText': 'Usa Ctrl y la rueda para acercar el mapa',
    'CooperativeGesturesHandler.MacHelpText': 'Usa ⌘ y la rueda para acercar el mapa',
    'CooperativeGesturesHandler.MobileHelpText': 'Usa dos dedos para mover el mapa',
  } });
  if (!elemento.isConnected) { mapa.remove(); return null; }
  tramos.forEach((t, i) => {
    mapa.addSource(`t${i}`, { type: 'geojson', data: { type: 'Feature', properties: {}, geometry: { type: 'LineString', coordinates: t.puntos } } });
    mapa.addLayer({ id: `t${i}`, type: 'line', source: `t${i}`, layout: { 'line-cap': 'round', 'line-join': 'round' },
      paint: t.pie
        ? { 'line-color': token('--tenue'), 'line-width': 4, 'line-dasharray': [0.1, 1.8] }
        : { 'line-color': t.color, 'line-width': 6 } });
  });
  const extremo = (p, clase) => new Marker({ element: Object.assign(document.createElement('div'), { className: clase }) }).setLngLat(p).addTo(mapa);
  extremo(tramos[0].puntos[0], 'yo');
  new Marker({ color: token('--marca') }).setLngLat(tramos.at(-1).puntos.at(-1)).addTo(mapa);
  return { quitar: () => mapa.remove() };
}
