# 006. Salidas de madrugada

- **Estado:** aceptada por Ricardo
- **Fecha:** 25-12-2026

## Contexto

Un viaje que sale el viernes a las 23:50 figura en los horarios como «viernes, 24:30» cuando pasa el sábado a las 00:30. En los horarios del 24-12-2026 hay 1.263 viajes con pasos de madrugada, y 302 cruzan la medianoche.

El usuario debe ver siempre la fecha real: sábado, 00:30.

## Opciones

| | A favor | En contra |
|---|---|---|
| **Convertir al consultar** | El viaje sigue entero e igual que lo publica el operador | Cada consulta mira varios días |
| **Convertir al guardar** | Consulta más simple | Hay que partir en dos cada viaje que cruza; complica el tiempo real y el cumplimiento, que necesitan el viaje entero y su día de servicio |

## Decisión: convertir al consultar

- Se guarda «viernes, 24:30» y la API devuelve «sábado, 00:30», con fecha y hora completas.
- Cada consulta mira tres días de servicio: ayer, por los viajes que siguen de madrugada; hoy; y mañana, para que de noche salgan los primeros del día siguiente.
- Cada día usa la última versión del horario que lo cubre.

## Consecuencias

- Ninguna aplicación cliente tiene que saber que existen las 24:30.
- Un paso a las 48:00 o más no se encontraría. El máximo publicado hoy son las 30:41.

## Cómo sabremos si nos equivocamos

- Si las consultas de una parada pasan de 100 ms. Ahora tardan unos 20 ms en local.
