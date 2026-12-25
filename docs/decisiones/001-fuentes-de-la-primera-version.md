# 001. Fuentes de la primera versión y qué prometemos

- **Estado:** aceptada por Ricardo
- **Fecha:** 24-12-2026

## Contexto

YaViene nace porque el transporte de Málaga no siempre cumple y la gente no puede saberlo de antemano. Hay que decidir qué operadores entran primero y qué garantizamos al usuario.

Lo medido está en [docs/fuentes](../fuentes/README.md). Lo esencial:

- EMT y Cercanías tienen tiempo real abierto.
- El Metro y las líneas de Avanza del Consorcio lo tienen, pero no hemos encontrado acceso público.
- El GTFS del Consorcio incluye en festivos viajes que no circulan.

## Opciones

| | A favor | En contra |
|---|---|---|
| **A. Solo EMT y Cercanías** | Todo con tiempo real; lo más rápido | Sin metro, muchas rutas por la ciudad salen mal |
| **B. EMT, Cercanías y Metro; Consorcio después** | Cubre la ciudad con datos limpios | Los pueblos sin tren esperan |
| **C. Los cuatro a la vez** | Cobertura completa desde el primer día | Retrasa la salida y arriesga mostrar buses que no existen |

## Decisión

**1. Alcance: opción B.** El Consorcio es lo siguiente, cuando los festivos estén corregidos y contrastados con su API. El modelo de datos debe admitirlo desde el principio.

**2. No prometemos un 100 % de precisión.** Un atasco o una avería posteriores a la consulta no se pueden predecir. En nuestra muestra, la predicción de la EMT ya variaba unos 40 segundos con solo un minuto de antelación. Prometemos:

> Cada hora indica de dónde sale y qué margen tiene, y publicamos cuánto acertamos.

**3. Historial de cumplimiento**, por línea, parada y franja horaria. La app muestra los últimos 30 días y guardamos un año y medio para estudiar variaciones (ver [002](002-grabacion-e-historico.md)):

- Solo para EMT y Cercanías. Sin tiempo real no se puede saber si el Metro o el Consorcio cumplen, y la app lo dirá así.
- La hora de paso se deduce de posiciones y predicciones: es *estimada*, no oficial.
- Se guarda también cada versión de los horarios, para detectar cambios y comparar con el que estaba vigente ese día.
- El pasado no se puede descargar: el historial empieza el día que empecemos a grabar.

**4. Avisos de retraso o adelanto dentro de la app**, mientras se consulta una ruta. Las notificaciones push siguen fuera de la primera versión.

## Consecuencias

- Hay que poner en marcha la grabación pronto, siempre en marcha (ver [002](002-grabacion-e-historico.md)).
- Hay que pedir a Metro y Consorcio acceso a su tiempo real, y a la EMT confirmación de la licencia.
- Los datos de cumplimiento se publican con método y número de muestras, sin valoraciones: así son defendibles.

## Cómo sabremos si nos equivocamos

- Comparando cada predicción con la hora de paso estimada. Objetivo por fijar cuando haya un mes de datos.
- Si muchas búsquedas empiezan o acaban en municipios que solo cubre el Consorcio, habrá que adelantarlo.
- Si Metro o Consorcio abren su tiempo real, se revisa esta decisión.
