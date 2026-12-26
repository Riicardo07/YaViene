# 011. Buses interurbanos del Consorcio

- **Estado:** propuesta; Ricardo pide añadirlos el 26-12-2026 y falta que revise cómo se tratan los festivos
- **Fecha:** 26-12-2026

## Contexto

Los pueblos sin tren dependen de las líneas M del [Consorcio](../fuentes/consorcio.md). La [001](001-fuentes-de-la-primera-version.md) las dejó para cuando los festivos estuvieran corregidos: su GTFS añade el servicio especial sin quitar el ordinario, y solo trae los festivos del año en curso.

## Festivos

| | A favor | En contra |
|---|---|---|
| **Corregirlos con una regla propia** (elegida) | Una sola descarga; se puede probar | Hay que mantener la lista de festivos |
| **Pedir cada día a la API** | Es la fuente del propio Consorcio | 97 peticiones por día consultado; no admite año y en festivos también devuelve horarios de lunes a viernes |
| **No mostrar interurbanos en festivos** | Imposible equivocarse | Deja sin datos a 50 líneas que sí circulan |

Para cada línea y día:

1. Si hay un servicio hecho solo para esa fecha, ese y ninguno más.
2. Si es festivo en Andalucía, el que el Consorcio ha añadido ese día. Si no hay, el de los domingos.
3. Si es festivo y la línea no tiene ninguno de los dos, no circula. Es preferible callar un bus dudoso a mandar a alguien a esperarlo.
4. El resto de días, el servicio normal.

La lista calculada para 2026 coincide con las 12 fechas que publica el Consorcio.

## Dónde se puede subir y bajar

Muchas líneas no dejan bajar al salir de Málaga ni subir al volver. El GTFS lo indica en `pickup_type` y `drop_off_type`, y la aplicación lo respeta en las salidas y en las rutas. Por eso el archivo de horarios pasa al formato 3.

## Precio

Depende de la zona donde se sube y donde se baja. El GTFS no la trae, así que la tarea diaria la pide a la API y la guarda en cada parada (formato 4). Si la API falla, se conservan las zonas del día anterior. Detalles en [tarifas](../fuentes/tarifas.md).

## Medido

| | Antes | Con el Consorcio |
|---|---|---|
| Archivo de horarios | 395 KB | 463 KB |
| Calcular Málaga–Mijas con el procesador 4 veces más lento | – | 1,6 s |

Comparado línea a línea con el número de viajes que da la API:

| Día | Líneas iguales |
|---|---|
| Lunes 28-12-2026 | 92 de 97 |
| Nochevieja | 91 de 97 |

De las demás, la API no devuelve nada en dos (M-103 y M-122) y en el resto hay un viaje de diferencia. Los festivos no se han podido contrastar: el 25-12 ya había pasado y para enero la API responde con 2026.

## Límites conocidos

- Sin tiempo real: siempre *según horario*.
- No conoce las fiestas locales ni las vacaciones escolares.
- Las paradas no tienen número: el GTFS no lo publica.

## Cómo sabremos si nos equivocamos

- El 1 y el 6 de enero de 2027, comparando con lo que anuncie el Consorcio.
- Si alguien espera un bus que no pasa.
