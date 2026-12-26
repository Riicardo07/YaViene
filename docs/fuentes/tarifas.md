# Tarifas del billete sencillo

Consultadas el 25-12-2026. Están escritas en `app/YaViene.Nucleo/Tarifas.cs`: si cambian, hay que actualizarlas a mano.

| Operador | Precio | Fuente |
|---|---|---|
| EMT | 1,40 € | [EMT Málaga](https://www.emtmalaga.es) |
| EMT, línea A (aeropuerto) | 4,00 € | Guías de viaje; falta confirmarlo en la EMT |
| Metro | 1,35 € | Su GTFS |
| Cercanías, 1 y 2 zonas | 1,80 € | Renfe |
| Cercanías, 3 zonas | 2,05 € | Renfe |
| Cercanías, 4 zonas | 2,70 € | Renfe |
| Cercanías, 5 zonas | 3,60 € | Renfe |

## Por confirmar

- **EMT:** una ordenanza de julio de 2026 prevé 1,50 €. No hemos encontrado desde qué día.
- **Zonas de Cercanías:** salen de [Wikipedia](https://es.wikipedia.org/wiki/Anexo:Estaciones_de_Cercan%C3%ADas_M%C3%A1laga), no de Renfe. Contamos las que hay entre la más cercana y la más lejana al centro del trayecto. El Chorro y Las Mellizas no tienen zona asignada: sus rutas salen sin precio.

## Lo que no se calcula

Los buses interurbanos: entre 1,60 € y 6,25 € según las zonas (API del Consorcio, 26-12-2026). Las rutas que los usan salen sin precio, y solo se marca otra como la más económica si cuesta como mucho 1,60 €.

Tarjetas, abonos, descuentos y transbordos con tarjeta. Con la tarjeta de la EMT o la del Consorcio, la ruta más económica puede ser otra.
