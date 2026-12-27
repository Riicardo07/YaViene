# 012. Qué es cumplir y dónde se calcula

- **Estado:** propuesta
- **Fecha:** 27-12-2026

## Contexto

Quien usa YaViene quiere llegar a un sitio a una hora. Va a la parada, se sube y espera llegar cuando la aplicación le dijo. Ricardo define que un bus cumple cuando hace su recorrido completo y deja a la persona en su destino a la hora prevista.

Además pide que nada dependa de su ordenador ni de GitHub, y que la aplicación siga funcionando si falla cualquier servicio.

## Qué es cumplir

Un viaje cumple **para quien va de una parada a otra** si pasan las tres cosas:

1. **Se pudo subir:** no salió de su parada más de 1 minuto antes de la hora.
2. **Llegó a tiempo**, según lo que pidió la persona (ver abajo).
3. **Hizo todo el recorrido** entre las dos, sin cancelarse ni saltárselas.

| Lo que pidió | Llegar a tiempo es |
|---|---|
| **Llegar a las 9:00** | Estar allí a las 9:00 como muy tarde. No hay margen |
| **Salir a las 9:00**, o ahora | Llegar como mucho 5 minutos después de lo previsto |

Consecuencias:

- **Al pedir una hora de llegada, no basta con que el horario oficial llegue justo.** Si ese bus suele ir 4 minutos tarde, hay que proponer uno anterior. Con el histórico se elegirá el que llegue a tiempo contando el retraso habitual.
- El dato general de una línea usa el margen de 5 minutos, porque ahí nadie ha pedido una hora de llegada.
- Se guarda la hora de cada paso, no solo si cumplió: las dos reglas salen de los mismos datos y se pueden cambiar.

Si faltan datos, el viaje queda como «sin datos», nunca como incumplido.

## Para qué sirve el histórico

| Uso | Qué se guarda |
|---|---|
| Decir cuánto cumple cada línea | Retraso en cada parada, por franja horaria y tipo de día |
| Predecir la llegada | Cuánto se tarda de verdad entre cada dos paradas seguidas, por franja horaria y tipo de día |

Hoy se supone que un bus que va 3 minutos tarde seguirá 3 minutos tarde. Con lo que suele tardar cada tramo a esa hora se puede saber si recuperará o perderá más. Solo se usará si acierta más que el método actual, medido como en la [007](007-tiempo-real.md).

## Dónde se calcula

| | A favor | En contra |
|---|---|---|
| **Todo en Cloudflare** (elegida por Ricardo) | Automático; sin GitHub ni ordenador; sin más claves | Límites ajustados; hay que escribirlo en JavaScript |
| **GitHub con un permiso temporal** | Se reutiliza el código en C# | Depende de GitHub |
| **El ordenador de Ricardo** | Lo más sencillo | Tiene que estar encendido |

Cada minuto, el grabador pasa los datos que ya ha descargado a un contador (Durable Object), que apunta el paso por cada parada y guarda los totales. No se vuelve a leer lo grabado, así que no gasta la descarga de Neon ni necesita una clave de lectura. Cambia el punto 2 de la [002](002-grabacion-e-historico.md).

Si el contador falla, la grabación sigue: los originales permiten rehacerlo durante 30 días.

## Cómo se sabe a qué hora pasó

Es la última hora prevista antes de que la parada desaparezca de la lista del operador, y solo si hay un vehículo haciendo ese viaje. Si la parada se deja de ver más de 3 minutos antes de su hora, no se apunta nada.

Comparado con el momento en que el GPS pasa más cerca de la parada, el domingo 27-12-2026 de 22:31 a 22:45:

| | Pasos comparados | Diferencia mediana | A menos de 1 min | A menos de 2 min |
|---|---|---|---|---|
| EMT | 481 | 10 s antes | 95 % | 99 % |
| Cercanías | 12 | 20 s después | 75 % | 100 % |

Todos los viajes apuntados existen en el horario. La EMT solo predice una de cada cinco paradas; en las demás habrá que repartir el tiempo.

En un PC cuesta entre 1,5 y 2 ms por minuto y fuente, y 9 ms la primera vez.

## Sin comprobar

- El acierto en hora punta y en laborable, y el de Cercanías: 12 pasos no bastan.
- Cuánta CPU gasta el contador en Cloudflare. Su documentación habla de 30 segundos para los Durable Objects y de 10 ms para el plan gratuito. Se diseña para 10 ms.
- El límite de 100.000 peticiones al día es de toda la cuenta. Si el público lo agota, también podrían pararse el grabador y el contador hasta el día siguiente.

## Cómo sabremos si nos equivocamos

- Si predecir con lo que suele tardar cada tramo no mejora el error medido en la 007.
- Si más de un 5 % de los viajes de la EMT quedan «sin datos».
