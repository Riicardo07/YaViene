# 005. Acceso a PostgreSQL desde C#

- **Estado:** sustituida por la [009](009-alojamiento.md): los horarios van en un archivo
- **Fecha:** 24-12-2026

## Contexto

Cada versión de los horarios tiene más de un millón de horas de paso (ver [004](004-modelo-de-horarios.md)), que se cargan de golpe y después se consultan muchas veces.

## Opciones

| | A favor | En contra |
|---|---|---|
| **EF Core, y Npgsql para la carga masiva** | Crea y versiona las tablas; consultas en C#; muy pedido en empresas | Dos formas de acceder a los datos |
| **Solo Npgsql** | Control total del SQL; una dependencia | Tablas y cambios escritos a mano |

## Decisión: EF Core y Npgsql

- EF Core define las tablas, las migraciones y las consultas.
- La carga usa `COPY`, la carga masiva de PostgreSQL, en la misma transacción: se guarda el horario entero o nada.
- Un horario ya importado se reconoce por la huella de sus datos y no se repite (ver [008](008-actualizacion-de-horarios.md)).
- Se conservan las dos últimas versiones de cada operador.

Medido en local con PostgreSQL 17 y los horarios del 24-12-2026:

| | Resultado |
|---|---|
| Leer, validar y guardar los tres horarios | 27 s |
| Volver a ejecutarlo sin cambios | 6 s |
| Tamaño de una versión de los tres | 192 MB |
| Próximas cinco salidas de una parada | 0,25 ms |

## Consecuencias

- Dos versiones ocuparán unos 400 MB del 1 GB gratuito de Neon. Más de la mitad son índices.
- Las pruebas del almacén necesitan una PostgreSQL de verdad: una simulada no detectaría errores en `COPY`.

## Cómo sabremos si nos equivocamos

- Si la base supera los 700 MB. Entonces se cambiarían los identificadores de texto por números en `stop_times`.
- Si las consultas generadas por EF Core son lentas y hay que escribir muchas a mano.
