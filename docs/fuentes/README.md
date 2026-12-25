# Fuentes de datos

Verificadas el 24-12-2026 entre las 16:15 y las 16:25, con servicio reducido de Nochebuena. **Hay que repetir la medición un laborable en hora punta** antes de dar por buenas las cifras de tiempo real:

```
cd scripts/exploracion
npm install
node medir-tiempo-real.mjs 30
```

NAP: [Punto de Acceso Nacional](https://nap.transportes.gob.es) de datos de transporte, del Ministerio.

| Fuente | Horarios | Tiempo real | Licencia | Riesgo principal |
|---|---|---|---|---|
| [EMT](emt.md) | GTFS diario, limpio | GTFS-RT con posiciones, predicciones y avisos | CC BY 4.0 y licencia del NAP | Predicciones engañosas del viaje siguiente |
| [Renfe Cercanías](renfe-cercanias.md) | GTFS diario, limpio | GTFS-RT cada 20 s | CC BY 4.0 | Solo predice la próxima parada |
| [Metro](metro.md) | GTFS, limpio | Existe, pero solo en su app y Google Maps | Licencia del NAP | El calendario acaba el 14-01-2027 |
| [Consorcio](consorcio.md) | GTFS regional y API | Solo en su app y para líneas de Avanza | Reutilización permitida citando la fuente | Festivos con viajes de más |
| [OpenStreetMap](openstreetmap.md) | Calles | No aplica | ODbL | Obligaciones de la ODbL sobre bases derivadas |
