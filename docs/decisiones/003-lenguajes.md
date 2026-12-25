# 003. Lenguajes del servidor y del cliente

- **Estado:** aceptada por Ricardo; el servidor se sustituye por cálculos en el móvil en la [009](009-alojamiento.md)
- **Fecha:** 24-12-2026

## Contexto

El servidor importa horarios, calcula retrasos y busca rutas. El cliente enseña el mapa, las llegadas y las rutas en el móvil. Condiciones:

- Lo mantiene una persona, que ya conoce C#, Java, Python, TypeScript, Angular y React.
- El proyecto sirve también como portfolio para puestos full stack.
- No puede costar dinero al mes (ver [002](002-grabacion-e-historico.md)).

## Servidor

| | A favor | En contra |
|---|---|---|
| **C# con ASP.NET Core** | Rápido en cálculo; tiempo real integrado (SignalR); puede compartir código con una app .NET MAUI | Pocas librerías de transporte: habrá que escribir más |
| **Java con Spring Boot** | Rápido en cálculo; el mejor ecosistema de transporte (OpenTripPlanner) | Suele gastar más memoria y arrancar más lento |
| **Python con FastAPI** | El más rápido para empezar; bueno para analizar datos | Lento para un buscador de rutas propio |

**Decisión: C# con ASP.NET Core, sobre .NET 10.** Motivos de Ricardo: rendimiento al calcular rutas, no depender de muchas librerías y facilitar una futura app nativa.

## Cliente

| | A favor | En contra |
|---|---|---|
| **Angular, web instalable** | Un código para móvil y PC; se comparte con un enlace; no hay que pagar a las tiendas; muy pedido en puestos full stack | No comparte código con el servidor ni con una app MAUI |
| **Blazor, web instalable** | Todo en C#; sus componentes se reutilizan en una app MAUI | Primera carga más pesada; menos ofertas de empleo y librerías de mapas |
| **.NET MAUI, app nativa** | Mejor integración con el móvil; todo en C# | Las tiendas cobran por publicar; para iPhone hace falta un Mac |

**Decisión: Blazor.** Motivo de Ricardo: poder llevar la aplicación a nativa reutilizando el código C#. Angular era la alternativa recomendada por su peso en ofertas full stack, pero Ricardo ya lo conoce.

Se usará Blazor WebAssembly: se ejecuta en el navegador y se publica como archivos estáticos. Blazor Server necesita una conexión abierta con el servidor por usuario, mala idea en un móvil con cobertura irregular.

## Consecuencias

- El grabador sigue en JavaScript: es lo que ejecuta Cloudflare Workers de forma nativa y ya funciona.
- Elegir C# no descarta OpenTripPlanner, que se usa como un servicio aparte. Se decide en la fase 4.
- Primero la web. La app nativa sería MAUI Blazor Hybrid con las mismas pantallas, y no entra en la primera versión.
- El mapa necesitará algo de JavaScript, porque las librerías de mapas web están escritas en él.
- Servidor y cliente pueden compartir los tipos de datos de la API.

## Cómo sabremos si nos equivocamos

- Si importar y validar los horarios de los tres operadores cuesta más de dos semanas por falta de librerías.
- Si la primera carga en un móvil con 4G tarda más de 5 segundos. Se mide con la primera pantalla, antes de hacer las demás.
- Si el servidor no cabe en la memoria de un alojamiento gratuito.
