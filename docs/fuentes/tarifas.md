# Tarifas del billete sencillo

Consultadas el 25 y el 26-12-2026. Están escritas en `app/YaViene.Nucleo/Tarifas.cs`: si cambian, hay que actualizarlas a mano.

| Operador | Precio | Fuente |
|---|---|---|
| EMT | 1,40 € | [EMT Málaga](https://www.emtmalaga.es/tarifas), confirmado el 26-12-2026 |
| EMT, línea A (aeropuerto) | 4,00 € | Guías de viaje; falta confirmarlo en la EMT |
| Metro | 1,35 € | Su GTFS |
| Cercanías, 1 y 2 zonas | 1,80 € | Renfe |
| Cercanías, 3 zonas | 2,05 € | Renfe |
| Cercanías, 4 zonas | 2,70 € | Renfe |
| Cercanías, 5 zonas | 3,60 € | Renfe |

## Buses interurbanos

Depende de los saltos, que son las zonas de diferencia entre donde se sube y donde se baja. Tarifas del [Consorcio](https://ctmam.es/tarifas/), **vigentes hasta el 31-12-2026**:

| Saltos | 0 | 1 | 2 | 3 | 4 |
|---|---|---|---|---|---|
| Billete sencillo | 1,60 € | 1,75 € | 2,50 € | 3,75 € | 6,25 € |

- La M-168 (búho) cuesta 3,50 €.
- Cada bus se paga aparte: el transbordo solo rebaja con tarjeta.
- La tarea diaria compara estos precios con la API y falla si han cambiado, para que llegue un correo.
- La zona de cada parada sale de la API, línea a línea. Para las pocas que no la tienen se usa la de la parada más cercana, a menos de 500 metros.
- Comprobado el 26-12-2026: los saltos desde Málaga coinciden con la calculadora del Consorcio en sus 194 núcleos.
- La tarifa de la Feria de Málaga es otra y no está incluida.

## Por confirmar

- **EMT:** una ordenanza de julio de 2026 prevé 1,50 €. El 26-12-2026 su web sigue en 1,40 €.
- **Zonas de Cercanías:** salen de [Wikipedia](https://es.wikipedia.org/wiki/Anexo:Estaciones_de_Cercan%C3%ADas_M%C3%A1laga), no de Renfe. Contamos las que hay entre la más cercana y la más lejana al centro del trayecto. El Chorro y Las Mellizas no tienen zona asignada: sus rutas salen sin precio.

## Lo que no se calcula

Tarjetas, abonos, descuentos y transbordos con tarjeta. Con la tarjeta de la EMT o la del Consorcio, la ruta más económica puede ser otra.
