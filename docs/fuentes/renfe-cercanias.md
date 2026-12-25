# Renfe Cercanías Málaga (C1 y C2)

## Qué hay

| Recurso | URL |
|---|---|
| Horarios (GTFS, toda España) | https://ssl.renfe.com/ftransit/Fichero_CER_FOMENTO/fomento_transit.zip |
| Posiciones | https://gtfsrt.renfe.com/vehicle_positions.pb |
| Predicciones | https://gtfsrt.renfe.com/trip_updates.pb |
| Avisos | https://gtfsrt.renfe.com/alerts.pb |

Cada `.pb` existe también en `.json`. Funciona sin clave. Catálogo: https://data.renfe.com

## Licencia

CC BY 4.0. Hay que atribuir a Renfe.

## Frecuencia medida

Dicen 20 s y **se cumple**: posiciones y predicciones cambian cada 20 s, sin excepción en 17 cambios. Los avisos, entre 10 y 30 s. Los horarios se regeneran a diario.

## Calidad

- Málaga son las rutas con prefijo `32T`: 3.837 viajes, 23 estaciones con servicio, unas 123 circulaciones el 24-12. Sin referencias rotas.
- El horario solo cubre unas 4 semanas (hasta el 21-01-2027). Hay que importarlo con frecuencia.
- El GTFS nacional ocupa 296 MB descomprimido. Conviene filtrar Málaga al importar.
- Los campos vienen rellenos con espacios: hay que recortarlos o no casarán los identificadores. `trip_headsign` está vacío, así que el destino sale de la última parada.
- Los trenes de Málaga en tiempo real casan con el GTFS (8 de 8).
- **Solo predice la próxima parada**, sin `delay`. El retraso en las siguientes hay que propagarlo nosotros, y será *estimado*.
- El retraso parece real: el C2 de las 14:55 desde Álora salía con 62 min, y un aviso de la propia Renfe hablaba de ese mismo tren.
- En toda España, 233 de 434 predicciones coincidían al segundo con el horario. No sabemos si son trenes puntuales o si se devuelve el horario por falta de datos.

## Riesgos

1. No confundir «coincide con el horario» con «confirmado en vivo».
2. Un tren muy retrasado sigue circulando cuando su horario ya ha terminado: no se puede filtrar por hora programada.
3. Dos trenes diarios de la C2 hacia Álora figuran sin ninguna hora (60 viajes en el archivo del 24-12-2026; en toda España, 20.537). No podemos mostrarlos: el importador lo avisa y sigue.
