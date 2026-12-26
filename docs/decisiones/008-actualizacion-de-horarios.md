# 008. Actualización diaria de los horarios

- **Estado:** aceptada por Ricardo
- **Fecha:** 25-12-2026

## Contexto

El tiempo real se une a los horarios por el código del viaje. Si un operador los cambia y no los actualizamos, desaparecen las llegadas en vivo.

Comparación de los archivos del 24 y el 25-12-2026: los de Metro y Renfe son idénticos. El de la EMT es otro archivo con exactamente los mismos datos.

## Cómo funciona

`dotnet run -- <archivo>` descarga los horarios de cada operador, los valida y actualiza el archivo que usa la aplicación.

- **La huella es de los datos, no del archivo.** La EMT genera cada día un archivo distinto con los mismos datos.
- **Tres intentos** por archivo, a los 0, 30 y 90 segundos.
- **Un operador que falla no afecta a los demás** y conserva el horario que tenía.
- **Rechaza un cambio brusco:** algún día de los próximos siete con menos de la mitad de viajes que ahora. Si el cambio es verdadero, se descargan los archivos a mano y se importan con `dotnet run -- <archivo> <carpeta>`.
- **Falla si un horario acaba en menos de 7 días**, para enterarnos antes de que caduque.

## Tarea diaria, sin claves

Ricardo decide el 26-12-2026 que ninguna clave se guarde en GitHub, tampoco como secreto cifrado.

| | A favor | En contra |
|---|---|---|
| **Dejar los horarios en una release de GitHub** (elegida) | En la nube, gratis y sin claves | La aplicación se publica a mano |
| **Tarea en el ordenador de Ricardo** | Las claves no salen de él | Si está apagado, no hay horarios nuevos |
| **Secretos de GitHub** | Todo automático | Descartada por Ricardo |

1. `horarios.yml` se ejecuta en GitHub cada día a las 4:23 (5:23 en verano). Descarga los horarios completos de todos los operadores.
2. Si algo ha cambiado, deja el archivo en la release `horarios`. Usa el permiso temporal que GitHub crea para cada ejecución.
3. El puente lo recoge de ahí y lo recuerda 10 minutos. Si GitHub no responde, entrega el que se publicó con la aplicación.

- **Lo publicado ayer es la copia de seguridad.** Empezar de cero cada día dejaría la aplicación sin autobuses si la EMT falla a esa hora, y no permitiría detectar un cambio brusco.
- **La aplicación se publica desde el ordenador de Ricardo**, con su sesión de Cloudflare (ver el [README](../../README.md)).
- **Avisos:** si la tarea falla, GitHub manda un correo. Si aun así falta un horario, la aplicación lo dice en pantalla.
- Cada apertura de la aplicación gasta ahora una petición del puente, de las 100.000 diarias. Antes los horarios no contaban.

`pruebas.yml` pasa todas las pruebas en cada PR.

## Por resolver

- Nadie avisa si la tarea deja de ejecutarse. GitHub desactiva las de los repositorios públicos tras 60 días sin actividad, y hay que reactivarlas a mano. El grabador, que ya avisa a Healthchecks.io, podría vigilarlo.

## Cómo sabremos si nos equivocamos

- Si se rechazan cambios verdaderos, como el horario de verano, más de una o dos veces al año.
