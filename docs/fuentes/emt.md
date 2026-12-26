# EMT Málaga

## Qué hay

| Recurso | URL | Formato |
|---|---|---|
| Horarios | https://datosabiertos.malaga.eu/recursos/transporte/EMT/lineasYHorarios/google_transit_txt.zip | GTFS |
| Posiciones | https://gtfs.emtmalaga.es/GTFSRTapi/api/vehicleposition | GTFS-RT (protobuf) |
| Predicciones | https://gtfs.emtmalaga.es/GTFSRTapi/api/tripupdate | GTFS-RT (protobuf) |
| Avisos | https://gtfs.emtmalaga.es/GTFSRTapi/api/alert | GTFS-RT (protobuf) |
| Posiciones (portal) | https://datosabiertos.malaga.eu/recursos/transporte/EMT/EMTlineasUbicaciones/lineasyubicaciones.csv | CSV |

El GTFS-RT no figura en el portal municipal, pero sí en la [ficha de la EMT en el NAP](https://nap.transportes.gob.es/ConjuntoDato/Detail/1293). Funciona sin clave.

**Corrige el supuesto inicial del proyecto**: sí hay predicciones de llegada, y cada bus trae ya su `trip_id`.

## Licencia

- Horarios y CSV: CC BY 4.0, según el portal municipal. Hay que atribuir a la EMT y al Ayuntamiento de Málaga.
- GTFS-RT: la ficha del NAP enlaza los tres recursos y declara la [licencia de datos del NAP](https://nap.transportes.gob.es/licencia-datos), que permite el uso comercial. Obliga, entre otras cosas, a:
  - mostrar «Powered by MITRAMS» con enlace a https://www.transportes.gob.es y decir si los datos son en bruto o elaborados;
  - mantener actualizada la información mostrada y no falsearla;
  - no sugerir que el Ministerio respalda la app.
- Duda menor: la licencia habla de datos del Ministerio y el servidor es de la EMT. Conviene pedir a la EMT que lo confirme por escrito antes de publicar.

## Frecuencia medida

| Recurso | Dicen | Medido |
|---|---|---|
| GTFS-RT, posición de un mismo bus | — | Nueva cada 60 s (mediana; máximo 130 s) |
| GTFS-RT, antigüedad de la posición al recibirla | — | Mediana 36 s, máximo 76 s |
| GTFS-RT, predicciones | — | Cambian cada 60 s |
| CSV del portal | Cada minuto | Un solo cambio en 6 min: de las 16:15:08 a las 16:20:11 |
| Horarios | — | Fichero generado hoy a las 05:10 |

La hora de la cabecera del GTFS-RT es la de la petición. **No sirve para saber si los datos son recientes**: hay que mirar la hora de cada vehículo.

## Calidad

Horarios: 48 líneas, 31.018 viajes, 1.115 paradas con servicio, vigencia hasta el 28-02-2027. Sin referencias rotas ni horas incoherentes. `calendar.txt` está vacío: todo va en `calendar_dates.txt`, algo válido en GTFS que el importador debe soportar. Falta `agency.txt`, que es obligatorio.

El [CSV de líneas y paradas](https://datosabiertos.malaga.eu/recursos/transporte/EMT/EMTLineasYParadas/lineasyparadas.csv) tiene 9 paradas más: las de los buses turísticos (92 y 93) y las de la línea 91 al Jardín Botánico. No están en el GTFS, así que no hay horario que enseñar y la aplicación no las incluye (26-12-2026).

Tiempo real:

- Los 351 viajes vistos existen en el GTFS y circulaban ese día. No hace falta adivinar qué viaje hace cada bus.
- No publica el retraso (`delay`), solo la hora prevista. El retraso se obtiene restando la hora programada.
- Solo predice algunas paradas: la mediana es el 21 % de las del viaje. El resto hay que interpolarlo.
- Identifica la parada por su orden en el viaje (`stop_sequence`), sin `stop_id`. Renfe hace lo contrario.
- No dice qué bus hará el viaje siguiente. Lo dice el horario, en `block_id`: los viajes de un mismo servicio y bloque los hace seguidos un mismo bus (sin solapes en los 31.018).
- Al renovar los datos, una vez por minuto, `tripupdate` responde unos segundos con un error 500 o con una lista válida pero a medias (26 viajes o ninguno, en lugar de 202; 25-12, 14:58).
- Marca paradas en las que un bus no se detiene (`SKIPPED`), como la 16.ª de varios viajes de las líneas 31 y 22 el 25-12.
- Entre el 5 y el 6 % de las predicciones son de paradas por las que el bus ya ha pasado (25-12, 14:47): hay que descartarlas.
- Viajes en curso: desvío creíble, con mediana de −2 min y el 80 % entre −7 y +2.
- **Viajes siguientes: no son fiables.** En 158 de 160, la predicción hace salir al bus de cabecera antes de su hora, porque ignora la espera. Mostrarlo tal cual haría perder el bus o esperar de más. Habría que tomar como salida la más tardía entre la predicha y la programada.
- El portal municipal responde 403 a los programas que no envían `User-Agent`; el Metro también.
- El CSV incluía 35 buses que no estaban en las posiciones GTFS-RT. No sabemos si están fuera de servicio.

Precisión aproximada, comparando cada predicción con la última emitida antes de que la parada desaparezca (no es la hora real de paso):

| Antelación | Muestras | 80 % central del error |
|---|---|---|
| 1 min | 930 | −40 a +41 s |
| 2 min | 381 | −61 a +53 s |
| 3 min | 128 | −36 a +62 s |

No hay muestra suficiente para antelaciones mayores.

## Riesgos

1. Dependemos de un único servidor de la EMT, sin garantía de continuidad.
2. Si el GTFS-RT cae, el CSV municipal sirve de respaldo parcial, solo con posiciones.
3. El GTFS-RT falla de vez en cuando con un JSON de error (`{"Message":"An error has occurred."}`) en lugar de protobuf: 1 de 30 respuestas de `tripupdate` desde el PC y 1 de 12 peticiones desde Cloudflare, esta con HTTP 500. Hay que reintentar y comprobar que el contenido es válido. El CSV también dio un 503 en 35 peticiones.
