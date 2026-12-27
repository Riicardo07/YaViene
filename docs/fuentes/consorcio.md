# Consorcio de Transporte Metropolitano del Área de Málaga

## Qué hay

| Recurso | URL |
|---|---|
| GTFS de los 9 consorcios andaluces | https://api.ctan.es/v1/datos/UNIFICADO/gtfs.zip |
| API JSON (Málaga es el consorcio 4) | https://api.ctan.es/v1/Consorcios/4/ |
| Documentación | https://api.ctan.es/doc/ |

**Tiempo real: no hay en la API.** `paradas/{id}/servicios` parece dar próximas llegadas, pero su documentación solo describe la hora de paso, sin retraso ni posición. La app oficial sí muestra cuánto falta para el bus, pero [solo en las líneas de Avanza](https://ctmam.es/preguntas-frecuentes/). No hemos encontrado una fuente abierta con ese dato: hay que pedirlo al Consorcio.

## Licencia

El [aviso legal](https://api.ctan.es/avisolegal.html) permite la reutilización, también comercial. En una app exige citar:

> Información proporcionada por el Portal de Datos Abiertos de la Red de Consorcios de Transporte de Andalucía

No se puede sugerir que el Consorcio o la Junta apoyan la app. No garantizan la continuidad del servicio.

## Frecuencia medida

El GTFS se generó la noche anterior a la descarga (24-12, 00:10).

## Calidad

Málaga (prefijo `4_`): 97 líneas, 6.165 viajes, 1.329 paradas. Sin referencias rotas, pero es la fuente con más problemas:

- **Los festivos tienen viajes de más.** El servicio especial se añade sin quitar el ordinario: no hay ni una excepción de tipo «eliminar». El 25-12 salen 3.218 viajes, frente a unos 1.700 un laborable. Contrastado en la M-110: la API da solo los 89 viajes de Navidad, y el GTFS activa además el servicio de los viernes.
- El CSV está mal formado: 5 nombres de parada llevan comillas sin escapar (2 en Málaga). Un lector estricto falla o descarta paradas.
- Al menos una parada está fuera de la provincia por coordenadas erróneas («Dr. Roberto Olarra»).
- `trip_headsign` está vacío: el destino sale de la última parada.
- Hay calendarios hasta 2030, así que la vigencia no indica si el dato está al día.

Cómo se corrige todo esto está en la [decisión 011](../decisiones/011-buses-interurbanos.md). Además:

- La longitud de «Dr. Roberto Olarra» solo ha perdido el signo menos.
- La «V» al final del nombre marca las paradas de vuelta. La aplicación la quita.
- A alguna parada de otra provincia le falta la posición.
- La lista general de paradas de la API solo tiene 839 de las 1.329. Preguntando línea a línea (`lineas/{id}/paradas`) aparecen las demás, con las zonas del 1 al 5 en vez de la A a la E. De la M-103 y la M-122 responde un error 400.

## Riesgos

1. Mostrar buses que no existen en festivos. La API solo sirve para contrastar fechas próximas del año en curso.
2. Sin tiempo real, estas líneas serían siempre *según horario*, y no podríamos medir si se cumple.
