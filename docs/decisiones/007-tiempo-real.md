# 007. Tiempo real

- **Estado:** aceptada por Ricardo
- **Fecha:** 25-12-2026

## Contexto

Todos los viajes en tiempo real de EMT y Cercanías existen en los horarios guardados, pero EMT solo predice una de cada cinco paradas y Renfe, solo la siguiente. Ricardo pide verificar siempre que la información sea real.

## Opciones

| | A favor | En contra |
|---|---|---|
| **Directo del operador**, en memoria | Lo más reciente; no depende de Neon | El grabador y la API descargan lo mismo |
| **De lo grabado en Neon** | Una sola descarga | Hasta un minuto más de retraso; si falla el grabador, no hay tiempo real |
| **El grabador lo escribe en la base de datos** | La API solo consulta una tabla | Gasta más CPU, y ya roza el límite gratuito |

## Decisión: directo del operador, y verificado

La aplicación pide los datos cada 30 segundos a un puente en Cloudflare (ver [009](009-alojamiento.md)). Un dato en vivo solo se usa si pasa todas las comprobaciones; si falla alguna, se muestra la hora oficial como «según horario».

| Comprobación | Evita |
|---|---|
| La respuesta es válida, no llega a medias y tiene menos de 2 minutos | Errores y listas incompletas de la EMT |
| Hay un vehículo con posición de hace menos de 4 minutos | Predicciones que no respalda nadie |
| El desvío está entre −15 minutos y +2 horas | Errores y viajes iguales de otro día |
| El vehículo puede llegar a tiempo: 90 km/h en bus, 160 en tren | Llegadas imposibles |
| La hora no coincide al segundo con la oficial | Tomar por predicción el horario repetido |
| Un viaje sin empezar nunca se adelanta | Perder el bus: la EMT ignora la espera en cabecera |

- **En vivo:** predicción del operador para esa parada, con el viaje empezado y el vehículo en marcha.
- **Estimado:** calculado con el retraso de otras paradas del viaje. También si el vehículo lleva 3 minutos parado o si aún está haciendo el viaje anterior.
- **Cancelado:** el operador ha suprimido el viaje o la parada.

Para enlazar un bus con su viaje siguiente se guarda `block_id`, que amplía el modelo de la [004](004-modelo-de-horarios.md).

## Primera medida

El 25-12-2026, de 15:31 a 15:53, guardamos cada minuto las horas que mostraría la API para los viajes con datos en vivo y las comparamos con el paso real, calculado con las posiciones. El paso real tiene también su error, porque cada bus envía su posición una vez por minuto.

EMT, 1.146 pasos reales. Entre paréntesis, horas mostradas con 2 minutos de error o menos:

| Antelación | En vivo | Estimado |
|---|---|---|
| Menos de 2 min | 24 s (99 %) | 28 s (96 %) |
| 2 a 5 min | 46 s (91 %) | 44 s (90 %) |
| 5 a 10 min | 56 s (83 %) | 64 s (78 %) |
| 10 a 20 min | 97 s (66 %) | 77 s (71 %) |
| **Todas** | **33 s (92 %)** | **48 s (85 %)** |
| Hora oficial de esos mismos pasos | 116 s (52 %) | 120 s (50 %) |

- **Estimar compensa:** el error mediano es menos de la mitad que el del horario.
- **El acierto depende de la antelación mucho más que de la etiqueta.** A igual antelación, «en vivo» y «estimado» fallan parecido.
- Con 10 a 20 minutos de antelación, un tercio de los buses pasa más de un minuto antes de lo mostrado.
- Cercanías: solo 15 pasos reales, insuficiente para concluir nada.
- Falta un laborable, y las antelaciones de más de 20 minutos.

## Margen de error

Como el acierto depende de la antelación, cada hora «en vivo» o «estimada» lleva un margen en minutos. Es el mismo para las dos etiquetas:

| Antelación | Margen | Casos de la EMT que cubre |
|---|---|---|
| Menos de 2 min | ± 2 min | 97 % |
| 2 a 5 min | ± 2 min | 90 % |
| 5 a 10 min | ± 3 min | 93 % |
| 10 a 20 min | ± 4 min | 95 % |
| Más de 20 min | ± 6 min | Sin medir: es una suposición prudente |

Son provisionales: salen de la misma tarde de festivo con la que se comprueban. Las horas oficiales no llevan margen porque no sabemos cuánto fallan.

## Consecuencias

- Al arrancar, la API da solo horarios durante unos segundos. Si justo entonces la EMT responde a medias, hasta 30.
- Si una fuente cae más de 2 minutos, la respuesta lo indica (`tiempoReal: false`).
- Los límites de la tabla son una primera estimación. Hay que ajustarlos con el histórico.

## Cómo sabremos si nos equivocamos

- Si el error de las horas «en vivo» no es claramente menor que el del horario.
- Si un laborable en hora punta más del 20 % de los pasos de la EMT se quedan en «según horario» por falta de vehículo.
