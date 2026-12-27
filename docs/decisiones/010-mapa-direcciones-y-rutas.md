# 010. Mapa, direcciones y cálculo de rutas

- **Estado:** propuesta, en un boceto que funciona; pendiente de que Ricardo la revise
- **Fecha:** 26-12-2026

## Contexto

La aplicación necesita un mapa con todas las paradas, buscar sitios por su nombre y calcular rutas con hora de salida o de llegada. Sigue valiendo la [009](009-alojamiento.md): sin servidor y sin posibilidad de que cobren.

## Mapa: MapLibre y OpenFreeMap

| | A favor | En contra |
|---|---|---|
| **OpenFreeMap** | Sin clave, sin cuenta y sin límite de uso | Sin garantía: es un proyecto pequeño |
| **Google Maps, Mapbox** | Más detalle | Piden tarjeta y pueden cobrar |
| **Servidores de OpenStreetMap** | Datos iguales | Sus normas no permiten este uso |

Si OpenFreeMap falla, el mapa se queda sin calles, pero conserva las paradas y el dibujo de las rutas. MapLibre (BSD-3) se sirve desde nuestro sitio y solo se descarga al abrir un mapa.

## Direcciones: Photon

Gratis y sin clave, a cambio de no abusar: se espera 0,4 segundos desde la última letra. CartoCiudad, del IGN, encontraba peor los sitios. Si Photon falla, se puede elegir una parada.

## Rutas: RAPTOR en el móvil

RAPTOR busca por rondas: la primera encuentra lo más rápido con un vehículo; la segunda, con dos. Así se obtienen de una vez las opciones con menos transbordos y las más rápidas. Dijkstra exigiría crear un grafo con un millón de horas de paso.

- **Hora de llegada:** se da la vuelta al horario y se usa el mismo algoritmo.
- **Orden:** primero la más rápida, después la más económica y luego el resto por hora. Se quitan las que son peores en todo que otra.
- **Transbordos:** al menos un minuto de margen.

## Medido en local

En un Chromium con el procesador 4 veces más lento, el 26-12-2026:

| | Tiempo |
|---|---|
| Ver la cabecera, en visitas siguientes | menos de 0,1 s |
| Ver las paradas cercanas, en visitas siguientes | 2,1-2,3 s |
| Calcular una ruta | 0,5-0,8 s |

De esos 2 segundos, 0,85 son arrancar .NET y 0,2 leer los horarios. Bajar más exige compilar a código nativo (AOT), con más descarga la primera vez.

No hace falta por ahora: publicada el 26-12-2026, Ricardo la nota rápida en su móvil (sin cronometrar). Antes cada visita esperaba a la red hasta 3 segundos para comprobar el horario; ahora usa el guardado y lo renueva por detrás.

## Límites conocidos

- Los paseos son en línea recta más un 30 %, a 4,5 km/h. Un río o una autovía pueden alargarlos.
- Las rutas usan el horario oficial, sin los retrasos del momento.
- La línea del mapa une las paradas; no sigue las calles.
- Precios: ver [tarifas](../fuentes/tarifas.md).

## Privacidad

La ubicación no se envía como tal, pero OpenFreeMap sabe qué zona del mapa se mira y Photon recibe el texto que se busca. Se explica en Ajustes.

## Cómo sabremos si nos equivocamos

- Si una ruta tarda más de 2 segundos en un móvil modesto.
- Si OpenFreeMap o Photon fallan más de un día al mes.

## Fuentes

[RAPTOR, Microsoft Research](https://www.microsoft.com/en-us/research/publication/round-based-public-transit-routing/), [OpenFreeMap](https://openfreemap.org), [Photon](https://photon.komoot.io) y [MapLibre](https://maplibre.org).
