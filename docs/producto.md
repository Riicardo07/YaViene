# YaViene: documento de producto

Aprobado por Ricardo el 24-12-2026.

## Problema

Para moverse por Málaga hay que mirar varias aplicaciones, y ninguna dice si el horario se suele cumplir. La gente no sabe si su autobús viene tarde, si ya ha pasado o si le conviene el metro.

## Para quién

Personas que se mueven a diario sin coche: estudiantes, trabajadores y turistas.

## Qué prometemos

> Cada hora indica de dónde sale y qué margen tiene, y publicamos cuánto acertamos.

| Etiqueta | Significado |
|---|---|
| **En vivo** | Predicción o posición real del operador |
| **Estimado** | Calculado por nosotros |
| **Según horario** | Sin tiempo real: es la hora oficial |

## Pantallas de la primera versión

1. **Paradas y Mapa.** Buscador por nombre o por número de poste, favoritas, paradas cercanas y un mapa con todas.
2. **Parada.** Próximas llegadas, cada una con su etiqueta y los minutos de retraso o adelanto. Si la línea no circula: «Sin servicio hasta las 06:20».
3. **Cumplimiento.** Cuánto se ha cumplido el horario en los últimos 30 días, por línea, parada y franja. Solo EMT y Cercanías.
4. **Ruta.** Del origen al destino, con hora de salida o de llegada. Primero la más rápida, después la más económica y luego las demás. Avisa en pantalla si algo cambia mientras se consulta.
5. **Ajustes.** Tema claro u oscuro, color, tamaño del texto, pantalla inicial, casa y trabajo.

Si una fuente se cae, la app lo dice en la propia pantalla.

## Orden de entrega

| Versión | Qué se puede hacer | Fase |
|---|---|---|
| 0.1 | Consultar paradas y horarios por API | 1 |
| 0.2 | Ver llegadas en tiempo real por API | 2 |
| 0.3 | Usar las pantallas 1, 2 y 3 | 3 |
| 0.4 | Buscar rutas | 4 |
| 1.0 | Usarla en público | 5 |

## Fuera de la primera versión

- Venta de billetes, cuentas de usuario y notificaciones push.
- Buses interurbanos del Consorcio: son lo siguiente (ver [001](decisiones/001-fuentes-de-la-primera-version.md)).
- Turismo, bicicletas y patinetes.

## Privacidad

La ubicación se usa para buscar paradas y rutas, en el propio móvil, y no se guarda. Al ver el mapa, su proveedor sabe qué zona se mira; al buscar una dirección, el buscador recibe el texto ([010](decisiones/010-mapa-direcciones-y-rutas.md)). Favoritas y ajustes se guardan solo en el móvil.

## Cómo sabremos si funciona

- Acierto de las predicciones frente a la hora de paso estimada. Objetivo por fijar tras un mes de datos.
- Menos de un 1 % de minutos sin grabar por semana.
- Personas que la vuelven a usar. Cómo medirlo sin cuentas ni rastreo está por decidir.
