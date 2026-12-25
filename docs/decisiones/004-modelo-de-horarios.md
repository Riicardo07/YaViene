# 004. Cómo guardamos los horarios

- **Estado:** aceptada por Ricardo
- **Fecha:** 24-12-2026

## Contexto

EMT, Metro, Renfe y el Consorcio publican sus horarios en [GTFS](https://gtfs.org/documentation/schedule/reference/). Hay que guardarlos para mostrar llegadas, medir retrasos y buscar rutas.

Medido en los archivos del 24-12-2026:

| | EMT | Metro | Renfe (toda España) |
|---|---|---|---|
| Horas de paso | 915.959 | 98.808 | 1.802.691 |
| De ellas, a las 24:00 o más tarde | 25.546 | 3.605 | 9.206 |
| Hora más alta | 30 | 26 | 25 |

- Hoy ningún identificador de parada o viaje se repite entre operadores, pero nada lo garantiza.
- Los archivos cambian a menudo: el del Metro es del 22-12-2026 y el de Renfe, del 23-12-2026.

## Opciones

| | A favor | En contra |
|---|---|---|
| **A. Estructura GTFS** | Estándar conocido y documentado; importar es casi copiar; los datos de tiempo real usan los mismos identificadores; compatible con OpenTripPlanner | Heredamos sus rarezas |
| **B. Modelo propio** | Nombres y tablas a nuestra medida | Hay que diseñar, traducir y mantener; cada error de traducción es nuestro |

## Decisión: opción A

Se importan solo los archivos y campos que se usan, con los nombres de GTFS. Con tres ampliaciones:

1. **Operador en la clave.** Una parada se identifica por operador e `stop_id`, no solo por `stop_id`.
2. **Versión del horario.** Cada importación tiene su versión, con la fecha y la huella de los datos. Un paso de febrero se compara con el horario vigente en febrero.
   - En el archivo que descarga la aplicación, solo la versión vigente y, si empieza más tarde, la siguiente (ver [009](009-alojamiento.md)).
   - Las anteriores, como archivo comprimido. De Renfe, solo la parte de Málaga: el archivo completo ocupa 15,6 MB y guardarlo a diario llenaría el almacén.
3. **Horas en segundos desde el inicio del día de servicio.** Las 25:10 se guardan como 90.600, junto a la fecha del servicio. Se convierten a hora real solo al mostrarlas. GTFS cuenta desde «mediodía menos 12 horas», para que funcione en los cambios de hora.

## Consecuencias

- La API no expone GTFS tal cual: usa nombres pensados para la aplicación.
- Hay que guardar cada versión nueva de los horarios desde ya. Lo hace el importador (ver [008](008-actualizacion-de-horarios.md)); la primera es la del 24-12-2026, en `datos/horarios/`, fuera de git.
- El Consorcio se podrá añadir sin cambiar las tablas.

## Cómo sabremos si nos equivocamos

- Si aparecen muchas excepciones por operador en las consultas.
- Si el archivo de horarios pasa de 1 MB.
