# GenXExcel

Studio de escritorio que convierte un `.xlsx` en una aplicación de escritorio real: importás tu Excel, revisás las tablas/relaciones/fórmulas que detecta, y obtenés (a) una app CRUD funcionando sobre SQLite y (b) el **código fuente C# completo**, compilable y mantenible sin depender del Studio.

Pensado para el power user de Excel (contador, administrativo, taller) que gestiona su operación en hojas de cálculo y sufre los problemas clásicos: archivos corruptos, versiones duplicadas, fórmulas rotas, cero trazabilidad.

## Cómo funciona

1. Elegís un `.xlsx` en el Studio.
2. El Studio infiere tablas, tipos de columna, relaciones (por convención `ClienteId`/`IdCliente`) y fórmulas por columna (si todas las filas de una columna comparten la misma fórmula con la misma forma).
3. Confirmás las relaciones propuestas.
4. Generás: el Studio renderiza el proyecto completo desde plantillas, lo valida y formatea con Roslyn, corre `dotnet build` real, **siembra los datos originales del Excel** en la base SQLite y lanza la app resultante.

Cada generación es un proyecto Avalonia + Dapper + SQLite standalone: no tiene ninguna dependencia del Studio en tiempo de ejecución.

## Stack

| | |
|---|---|
| Runtime | .NET 8 (LTS) |
| UI (Studio y app generada) | Avalonia UI + [Material.Avalonia](https://github.com/AvaloniaCommunity/Material.Avalonia) (MVVM con `CommunityToolkit.Mvvm`) |
| Lectura de Excel | ClosedXML |
| Persistencia (app generada) | SQLite (`Microsoft.Data.Sqlite` + Dapper) — el schema es dinámico, se conoce recién al generar |
| Generación de código | Scriban (plantillas) + Roslyn (valida y formatea antes de escribir a disco) |
| Motor de fórmulas | Parser [XLParser](https://github.com/spreadsheetlab/XLParser) + evaluador propio (lista cerrada de funciones, ver abajo) |

## Estructura

```
src/
├── Studio/
│   ├── GenXExcel.Studio.App/          # Avalonia app del Studio
│   ├── GenXExcel.Studio.Import/       # Lector ClosedXML, inferencia de tipos, relation-detector, formula-extractor
│   └── GenXExcel.Studio.Generation/   # Plantillas Scriban + pipeline Roslyn
└── Shared/
    ├── GenXExcel.Shared.Definition/    # AppDefinition versionado: el contrato central del sistema
    └── GenXExcel.Shared.FormulaEngine/ # Parser + evaluador de fórmulas (embebido tal cual en cada app generada)
templates/           # .scriban por archivo generado + estáticos (App.axaml, csproj, etc.)
tests/               # un proyecto de test por proyecto de src/, mismo nombre + .Tests
generated-output/    # (gitignored) proyectos generados durante desarrollo/pruebas
```

## Compilar y probar

Sin `.sln` explícito: `dotnet build`/`dotnet test` desde la raíz operan sobre todos los proyectos.

```
dotnet build
dotnet test
```

El test más importante es el de `GenXExcel.Studio.App.Tests`: arma un `.xlsx` real en memoria, corre el flujo completo del Studio (importar → generar → `dotnet build` real → sembrar datos → verificar SQLite), sin mocks. Es lento (~5-10 s) porque compila un proyecto .NET real en cada corrida — es intencional: el gate de "el código generado siempre compila y corre" es la garantía central del producto.

Correr el Studio:

```
dotnet run --project src/Studio/GenXExcel.Studio.App
```

## Motor de fórmulas: subconjunto soportado

El evaluador soporta exactamente esta lista (nombres en español e inglés). Todo lo que no está acá es "no soportado por contrato", no una carencia silenciosa: la columna se degrada visiblemente (queda como campo editable normal) en vez de mostrar un resultado incorrecto.

- **Lógicas**: `SI`/`IF`, `Y`/`AND`, `O`/`OR`, `SI.ERROR`/`IFERROR` (con evaluación perezosa de ramas)
- **Agregación**: `SUMA`/`SUM`, `PROMEDIO`/`AVERAGE`, `CONTAR`/`COUNT`, `CONTARA`/`COUNTA`, `MIN`, `MAX`
- **Fecha**: `HOY`/`TODAY`, `AHORA`/`NOW`, `AÑO`/`YEAR`, `MES`/`MONTH`, `DIA`/`DAY`
- **Texto**: `CONCATENAR`/`CONCATENATE`, `MAYUSC`/`UPPER`, `MINUSC`/`LOWER`, `ESPACIOS`/`TRIM`
- **Aritmética**: `+ - * / ^ %`, comparaciones, referencias de celda y **rangos horizontales** (`B2:D2`) dentro de la misma fila

`BUSCARV`/`VLOOKUP`, `SUMAR.SI`/`SUMIF` y `CONTAR.SI`/`COUNTIF` están explícitamente **fuera de v1**: el modelo de evaluación es "una fila a la vez", y estas funciones necesitan ver la tabla completa. Se detectan y reportan con un mensaje específico en vez de un error genérico.

## Estado actual

Iteraciones 0 a 4 del plan completas (ver `GenXExcel-plan-dotnet.md`): import de una o varias hojas relacionadas, CRUD generado con backup/auditoría/papelera, relaciones con integridad referencial, motor de fórmulas y export a `.xlsx`. Las iteraciones 5-7 (wizard completo, empaquetado con auto-update, rendimiento) quedan condicionadas a validación con usuarios reales.
