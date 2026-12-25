# 008. Actualización diaria de los horarios

- **Estado:** aceptada por Ricardo; se ejecutará en GitHub Actions cuando se suba el repositorio
- **Fecha:** 25-12-2026

## Contexto

El tiempo real se une a los horarios por el código del viaje. Si un operador los cambia y no los actualizamos, desaparecen las llegadas en vivo.

Comparación de los archivos del 24 y el 25-12-2026: los de Metro y Renfe son idénticos. El de la EMT es otro archivo con exactamente los mismos datos.

## Cómo funciona

`dotnet run -- <archivo>` descarga los tres horarios, los valida y actualiza el archivo que usa la aplicación.

- **La huella es de los datos, no del archivo.** La EMT genera cada día un archivo distinto con los mismos datos.
- **Tres intentos** por archivo, a los 0, 30 y 90 segundos.
- **Un operador que falla no afecta a los demás** y conserva el horario que tenía.
- **Rechaza un cambio brusco:** algún día de los próximos siete con menos de la mitad de viajes que ahora. Si el cambio es verdadero, se descargan los archivos a mano y se importan con `dotnet run -- <archivo> <carpeta>`.
- **Avisa por correo** mediante Healthchecks.io (variable `AVISO_HORARIOS`) si algo falla, si el horario publicado acaba en menos de 7 días o si la tarea no llega a ejecutarse.

## Por resolver

- GitHub desactiva las tareas de los repositorios públicos tras 60 días sin actividad. Healthchecks.io avisaría por correo; hay que reactivarla a mano.

## Cómo sabremos si nos equivocamos

- Si se rechazan cambios verdaderos, como el horario de verano, más de una o dos veces al año.
