# 009. Dónde se aloja todo

- **Estado:** aceptada por Ricardo; probada en local, sin publicar
- **Fecha:** 25-12-2026

## Contexto

Requisitos de Ricardo: que funcione siempre en el móvil, sin su ordenador, sin esperas aunque nadie lo haya usado en un día, con límites de sobra y **sin posibilidad de que le cobren**.

Medido: los horarios completos de EMT, Metro y Cercanías ocupan **0,42 MB** comprimidos. Caben en el móvil.

## Opciones

| | A favor | En contra |
|---|---|---|
| **Sin servidor: los cálculos en el móvil** | Nada que despertar; los horarios funcionan sin cobertura; el plan gratuito de Cloudflare no cobra, y ya se usa | Hay que rehacer parte de la API; la primera visita descarga la aplicación entera |
| **Servidor de Oracle Cloud** | Siempre encendido; la API actual sirve tal cual | Pide tarjeta para registrarse; puede retirar servidores con menos de un 20 % de uso, como sería este; hay que administrarlo |
| **Google Cloud Run** | Arranca en segundos | Descartada: puede cobrar |
| **Render** | Sin tarjeta | Descartada: cerca de un minuto de espera tras 15 sin uso |

## Decisión: sin servidor

| Pieza | Qué hace | Límite gratuito |
|---|---|---|
| **Aplicación** (Blazor WebAssembly) | Busca paradas, calcula las salidas y verifica el tiempo real en el móvil | Archivos estáticos sin límite en Cloudflare |
| **Horarios** | Un archivo que la aplicación guarda en el móvil | Igual |
| **Tarea diaria** (GitHub Actions) | Descarga los horarios, los comprueba y deja el archivo en una release | Sin límite en repositorios públicos |
| **Puente** (Cloudflare Workers) | Entrega al móvil lo último de EMT y Renfe, que no permiten leerlo desde una web | 100.000 peticiones al día |
| **Grabador** (Cloudflare y Neon) | Ya funciona | 5 GB de archivos |

Con una petición cada 30 segundos, 100.000 al día son unas 10.000 personas mirando la app 5 minutos. Al superarlo, Cloudflare responde con un error en lugar de cobrar, y la aplicación sigue con los horarios hasta el día siguiente. Quien entre por primera vez ese día recibe los de la última publicación, que se sirven sin límite desde `respaldo/`.

## Consecuencias

- Cambia la [003](003-lenguajes.md): se mantiene C# y Blazor, pero sin servidor ASP.NET Core.
- Cambia la [005](005-acceso-a-la-base-de-datos.md): los horarios dejan de necesitar PostgreSQL.
- Se aprovechan la lectura y validación de los horarios, la verificación del tiempo real y sus pruebas. Se rehacen las consultas a la base de datos.
- La ubicación del usuario no sale del móvil.
- El buscador de rutas de la fase 4 también se calcularía en el móvil. Es el mayor riesgo técnico.

## Medido en local

En un Chromium que simula un móvil modesto (procesador 4 veces más lento) con 4G de 9 Mb/s, el 25-12-2026:

| | Tiempo |
|---|---|
| Primera visita, con los archivos sin comprimir (3,9 MB) | 5,7 s |
| Visitas siguientes | 2,1-2,3 s, de los que 0,9 son leer los horarios |
| Buscar una parada | 0,2 s |
| Calcular las salidas de una parada | 0,1 s |

Sin conexión se abre igual, con los últimos horarios guardados. No se alcanza el objetivo de 1 segundo en las visitas siguientes: hay que repetirlo publicado y en un móvil real antes de optimizar más.

## Cómo sabremos si nos equivocamos

- Si la primera visita tarda más de 5 segundos con 4G, o las siguientes más de 1.
- Si calcular una ruta en un móvil modesto tarda más de 2 segundos.

## Fuentes

[Cloudflare Workers: precios](https://developers.cloudflare.com/workers/platform/pricing/) y [límites](https://developers.cloudflare.com/workers/platform/limits/), [GitHub Actions](https://docs.github.com/en/billing/concepts/product-billing/github-actions), [Oracle](https://docs.oracle.com/en-us/iaas/Content/FreeTier/resourceref.htm), [Cloud Run](https://cloud.google.com/run/pricing) y [Render](https://render.com/docs/free), consultadas el 25-12-2026.
