# YaViene

Transporte público de Málaga en tiempo real: llegadas, retrasos y rutas entre EMT, Metro, Cercanías y buses interurbanos.

En desarrollo, sin publicar. Los cálculos se hacen en el móvil, sin servidor ([decisión 009](docs/decisiones/009-alojamiento.md)).

| Carpeta | Qué hay |
|---|---|
| `app/` | Aplicación web, cálculo de salidas, importador de horarios y pruebas (C#) |
| `puente/` | Worker de Cloudflare que sirve la aplicación y le pasa el tiempo real |
| `grabador/` | Worker que graba el histórico de EMT y Cercanías |

- [Documento de producto](docs/producto.md)
- [Fuentes de datos](docs/fuentes/README.md)
- `docs/decisiones/`: registro de decisiones (ADR)

## Probarla en local

Hacen falta .NET 10 y Node. Desde `app/`:

```
dotnet publish YaViene.Web -c Release -o publicado
dotnet run --project YaViene.Importador -- publicado/wwwroot/horarios2.bin
```

La segunda orden descarga los horarios de hoy. Qué comprueba antes de aceptarlos está en la [decisión 008](docs/decisiones/008-actualizacion-de-horarios.md).

Desde `puente/`:

```
npm install
npm run dev
```

Y abre http://localhost:8787. Qué significan «En vivo» y «Estimado», y cómo se verifican, está en la [decisión 007](docs/decisiones/007-tiempo-real.md).

## Pruebas

`dotnet test` desde `app/`, y `npm test` desde `puente/` y `grabador/`.
