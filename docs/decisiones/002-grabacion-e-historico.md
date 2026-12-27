# 002. Dónde grabamos el tiempo real y cuánto lo guardamos

- **Estado:** aceptada por Ricardo
- **Fecha:** 24-12-2026

## Contexto

El historial de cumplimiento de la [001](001-fuentes-de-la-primera-version.md) exige grabar sin parar: lo que no se graba no se recupera.

Condición: **0 € al mes, sin posibilidad de que un descuido genere un cargo.**

Plazos decididos:

| Dato | Plazo | Motivo |
|---|---|---|
| Respuestas originales | 30 días | Rehacer cálculos si hay un error en el algoritmo |
| Cada paso por parada (hora programada y estimada) | 18 meses | Comparar fechas móviles: entre las Semanas Santas de 2027 y 2028 hay 385 días |
| Resumen diario por línea, parada y franja | Siempre | Tendencias a largo plazo |

Volumen, calculado con muestras del 24-12-2026 y grabando una vez por minuto:

| Dato | Al día | Total |
|---|---|---|
| Originales comprimidos (EMT y Renfe) | 56 MB | 1,7 GB en 30 días |
| Pasos por parada | 100.000 filas, unos 0,4 MB en columnas comprimidas | 0,2 GB en 18 meses |

El segundo tamaño es una simulación con retrasos inventados sobre el horario real de la EMT.

## Opciones gratuitas

Límites consultados en las páginas oficiales el 24-12-2026.

| | Espacio gratis | ¿Puede cobrar? | Otros problemas |
|---|---|---|---|
| **A. [Cloudflare Workers](https://developers.cloudflare.com/workers/platform/limits/) para descargar y [Neon](https://neon.com/docs/introduction/plans) para guardar** | 5 GB de archivos y 1 GB de PostgreSQL | No: Neon no pide tarjeta, y Workers gratuito da error al pasarse | Dos proveedores; 10 ms de CPU por ejecución; 5 GB de descarga al mes |
| **B. Cloudflare Workers y [R2](https://developers.cloudflare.com/r2/pricing/)** | 10 GB de archivos | Sí: R2 exige una suscripción y cobra lo que pase de 10 GB | 10 ms de CPU por ejecución |
| **C. [Oracle Always Free](https://docs.oracle.com/en-us/iaas/Content/FreeTier/freetier_topic-Always_Free_Resources.htm)** | 200 GB de disco | No, si no se pasa la cuenta a pago; pide tarjeta | Puede retirar servidores inactivos, y un grabador casi no gasta CPU. [En 2026 redujo a la mitad el plan sin anunciarlo](https://www.infoq.com/news/2026/07/oracle-cloud-free-tier-limits/) |
| **D. [Google Cloud](https://cloud.google.com/free/docs/free-cloud-features)** | 30 GB de disco | Sí, lo que pase del límite | Solo en Estados Unidos; hay que mantener el servidor |

Bases de datos gratuitas descartadas para los pasos por parada, unos 55 millones de filas en 18 meses:

- [Supabase](https://supabase.com/pricing): 500 MB, y pausa los proyectos tras una semana sin actividad.
- [Neon](https://neon.com/pricing): 1 GB por proyecto. Basta para los horarios y el resumen de los últimos 30 días, no para el resumen de años.
- [Cloudflare D1](https://developers.cloudflare.com/d1/platform/limits/): 500 MB por base y 100.000 filas escritas al día, justo nuestro volumen y sin margen.

## Decisión: opción A

1. Una tarea de Cloudflare descarga cada minuto las posiciones y predicciones de EMT y Renfe, y las guarda comprimidas en los archivos de Neon, en Fráncfort. No las interpreta: así consume poca CPU y no pierde datos por un error nuestro.
2. *(Cambia con la [012](012-cumplimiento.md): los pasos los calcula Cloudflare cada minuto.)* Un proceso diario aparte borra los originales de más de 30 días, calcula los pasos por parada y los guarda en archivos por columnas (Parquet), que se consultan con SQL. **Es el histórico, pero no una base de datos con servidor.**
3. El resumen diario se guarda siempre, también en Parquet. La base de datos que use la app tendrá solo los horarios y el resumen agregado de los últimos 30 días. Se elige más adelante, junto con el backend.

Ocupa unos 2 GB de los 5 disponibles. El proceso diario descarga unos 1,7 GB al mes de los 5 permitidos.

## Consecuencias

- Renfe se actualiza cada 20 s y grabaremos cada 60 s: la hora de paso de los trenes tendrá alrededor de un minuto de margen.
- Si se agota un límite gratuito, la grabación se para, pero no hay factura.
- Los minutos sin grabar se marcan como «sin datos», nunca como «no pasó».
- Los archivos son estándar: cambiar de proveedor consiste en copiarlos.
- El proceso diario tiene 30 días de margen: si falla, se puede repetir.

## Comprobado

El 24-12-2026, desde el centro de Cloudflare en Madrid, 23 de 24 peticiones a EMT y Renfe respondieron bien. La otra fue un error 500 de la EMT, igual que los vistos desde el PC. Se repite con `npx wrangler@4 dev --remote` en `scripts/exploracion/prueba-cloudflare`.

El grabador está en marcha desde las 19:00 del 24-12-2026, hora española, y guarda en Neon.

Cada escritura se revalida: se compara la huella MD5 del archivo enviado con la que devuelve Neon.

**Problema abierto: la CPU va muy justa.** El límite gratuito es de 10 ms por ejecución. Todas terminaron, pero Cloudflare puede cortar las que se pasen.

| Versión | Ejecuciones | Media | Máximo | Por encima de 10 ms |
|---|---|---|---|---|
| Compresión normal | 5 | 14 ms | 20 ms | 4 |
| Compresión ligera y cliente de firma reutilizado | 8 | 8,5 ms | 11 ms | 2 |

Propuesta: separar EMT y Renfe en dos tareas, cada una con su propio límite.

## Sin comprobar

- Que funcione igual desde otros centros: una tarea programada puede ejecutarse fuera de Madrid.
- Que los archivos borrados en Neon dejen de ocupar espacio: su documentación dice que el borrado es [«soft-delete»](https://neon.com/docs/storage/s3-compatibility). Si siguieran contando, los 5 GB se llenarían en unos tres meses. Hay que comprobarlo la primera semana.
- Que no haya un límite de escrituras. Neon [no cobra por operación](https://neon.com/docs/introduction/plans#object-storage) ni publica ninguno; haremos 172.800 al mes.

Si algo falla, se prueba la opción C.

## Cómo sabremos si nos equivocamos

- Más de un 1 % de minutos sin grabar en una semana.
- Un correo debe llegar a Ricardo si pasan 10 minutos sin archivos nuevos.

## Qué hace el grabador cuando algo falla

- **Falla una fuente y las demás no:** se guarda lo que haya. Cada fuente es independiente.
- **La fuente repite datos viejos:** se guardan. El proceso diario anota la antigüedad de cada posición y la marca como antigua si pasa de un umbral. Al conservar la antigüedad, el umbral se puede cambiar después.
- **Reintentos:** 3 intentos por fuente, a los 0, 3 y 10 segundos. Workers gratuito permite 50 peticiones por ejecución, y con 20 reintentos y las cuatro fuentes caídas serían 84. Al minuto siguiente se vuelve a intentar de todos modos.

## Aviso si se para la grabación

El grabador no puede avisar de su propia caída, así que se hace al revés: tras guardar cada minuto, avisa a [Healthchecks.io](https://healthchecks.io/pricing/) de que sigue vivo. Si pasan 10 minutos sin señal, Healthchecks.io envía el correo.

- Es gratis hasta 20 controles. Usaremos dos, uno para la EMT y otro para Renfe, para saber cuál falla.
- La dirección de cada control es privada: quien la tenga puede fingir que todo va bien. Se guarda como secreto.

## No confundir

| Situación | Cómo se detecta | Qué se hace |
|---|---|---|
| La línea no circula a esa hora | Por el horario | La app muestra «Sin servicio hasta las 06:20» |
| Debería circular, pero la fuente no da datos | El horario tiene viajes y no llegan datos | La app muestra la hora *según horario* y avisa de que no hay tiempo real |
| Nuestra grabación se ha parado | No hay archivos nuevos | Aviso a Ricardo; esos minutos quedan como «sin datos» |
