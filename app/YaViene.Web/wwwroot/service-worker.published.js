// Caution! Be sure you understand the caveats before publishing an application with
// offline support. See https://aka.ms/blazor-offline-considerations

self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall(event)));
self.addEventListener('activate', event => event.waitUntil(onActivate(event)));
self.addEventListener('fetch', event => event.respondWith(onFetch(event)));

const cacheNamePrefix = 'offline-cache-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;
const offlineAssetsInclude = [ /\.dll$/, /\.pdb$/, /\.wasm/, /\.html/, /\.m?js$/, /\.woff2$/, /\.json$/, /\.css$/, /\.woff$/, /\.png$/, /\.jpe?g$/, /\.gif$/, /\.ico$/, /\.blat$/, /\.dat$/, /\.webmanifest$/ ];
const offlineAssetsExclude = [ /^service-worker\.js$/, /^lib\/maplibre/ ];

// El horario se publica una vez al día y vale para semanas: el guardado sirve al momento y se renueva por detrás.
// Si ya tiene más de un día, se espera un poco al nuevo.
const UN_DIA = 24 * 60 * 60 * 1000;

async function horarios(event) {
    const request = event.request;
    const cache = await caches.open('horarios');
    const guardado = await cache.match(request);
    const red = fetch(request, { cache: 'no-cache' }).then(async r => {
        // El respaldo del puente puede ser más antiguo que lo guardado: solo sirve si no hay nada.
        if (guardado && (!r.ok || r.headers.has('x-respaldo'))) return guardado;
        if (r.ok) await cache.put(request, r.clone());
        return r;
    });
    if (!guardado) return red;
    if (Date.now() - Date.parse(guardado.headers.get('date')) < UN_DIA) {
        event.waitUntil(red.catch(() => { }));
        return guardado;
    }
    const limite = new Promise(r => setTimeout(r, 3000, guardado));
    return Promise.race([red.catch(() => guardado), limite]);
}

// Replace with your base path if you are hosting on a subfolder. Ensure there is a trailing '/'.
const base = "/";
const baseUrl = new URL(base, self.origin);
const manifestUrlList = self.assetsManifest.assets.map(asset => new URL(asset.url, baseUrl).href);

async function onInstall(event) {
    console.info('Service worker: Install');

    // Fetch and cache all matching items from the assets manifest
    // Cloudflare redirige index.html a /, y el navegador rechaza para una visita una copia que venga de una redirección.
    const assetsRequests = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
        .map(asset => new Request(asset.url === 'index.html' ? './' : asset.url, { integrity: asset.hash, cache: 'no-cache' }));
    await caches.open(cacheName).then(cache => cache.addAll(assetsRequests));
    // Sin esperar a que se cierren todas las pestañas, que en un móvil puede no ocurrir nunca.
    self.skipWaiting();
}

async function onActivate(event) {
    console.info('Service worker: Activate');

    // Delete unused caches
    const cacheKeys = await caches.keys();
    await Promise.all(cacheKeys
        .filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName)
        .map(key => caches.delete(key)));
}

async function onFetch(event) {
    if (new URL(event.request.url).pathname === '/horarios2.bin') return horarios(event);
    let cachedResponse = null;
    if (event.request.method === 'GET') {
        // For all navigation requests, try to serve index.html from cache,
        // unless that request is for an offline resource.
        // If you need some URLs to be server-rendered, edit the following check to exclude those URLs
        const shouldServeIndexHtml = event.request.mode === 'navigate'
            && !manifestUrlList.some(url => url === event.request.url);

        const request = shouldServeIndexHtml ? './' : event.request;
        const cache = await caches.open(cacheName);
        cachedResponse = await cache.match(request);
    }

    return cachedResponse || fetch(event.request);
}
