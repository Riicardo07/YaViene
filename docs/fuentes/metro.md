# Metro de Málaga (L1 y L2)

## Qué hay

Horarios en GTFS: https://metromalaga.es/GTFS/GTFS_METRO_MALAGA.zip (fichero generado el 22-12-2026).

**Tiempo real: existe, pero no hemos encontrado una dirección pública.** Desde junio de 2026 el Metro da la posición de sus trenes en GTFS Realtime a su app y a Google Maps. La [nota de la Junta](https://www.juntadeandalucia.es/presidencia/portavoz/infraestructuras/216332/MetrodeMalaga/digitalizacion/informacionreal/ubicacion/trenes) habla de integrarlo «en su open data», lo que da pie a pedir acceso. No aparece en Mobility Database ni en el listado del NAP.

Mientras no lo tengamos, se muestra como *según horario*.

## Licencia

El NAP publica estos horarios ([ficha](https://nap.transportes.gob.es/ConjuntoDato/Detail/1296)) con su [licencia de datos](https://nap.transportes.gob.es/licencia-datos). Las obligaciones son las descritas en [EMT](emt.md#licencia).

El Metro tiene además condiciones propias que no hemos podido leer: [Mobility Database](https://mobilitydatabase.org/feeds/gtfs/mdb-1017) enlaza un PDF de licencia y condiciones en metromalaga.es que hoy devuelve 404. Hay que pedirlo a info@metromalaga.es, junto con el acceso al tiempo real.

## Calidad

- 2 líneas, 9.441 viajes, 21 paradas con servicio. Sin referencias rotas ni horas incoherentes.
- Recoge los horarios especiales de Navidad (519 viajes el 24-12, 438 el 25-12, 604 un laborable de enero).
- **Caduca el 14-01-2027**: desde el 15 no hay ningún viaje. Lo normal es que publiquen otro antes, pero hay que detectarlo.

## Riesgos

1. Si el GTFS caduca sin relevo, la app debe decir «sin horario disponible», no «no hay más trenes».
2. Sin tiempo real no podemos detectar averías ni retrasos, ni medir si se cumple el horario.
