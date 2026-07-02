# GenXExcel (.NET Edition): Studio generador de aplicaciones a partir de Excel

## Resumen en una frase

Un power user de Excel (no programador) recorre un wizard de escritorio, importa su `.xlsx`, y obtiene **dos entregables**: (a) un instalador de una app de escritorio con SQLite, CRUD, relaciones y fórmulas funcionando, y (b) el **código fuente C# completo y compilable** de esa app, mantenible por cualquier desarrollador sin el Studio.

## Cambio de enfoque respecto al plan original (Electron)

| | Plan original (Electron) | Este plan (.NET) |
|---|---|---|
| Stack | Electron + React + Node | .NET 8 (LTS), C# |
| App generada | Runtime genérico que interpreta un `.gxapp` (metadata) | **Proyecto de código real** generado por el Studio: compilable, legible, sin dependencia del Studio |
| UI | React | Avalonia UI (XAML + MVVM) |
| Persistencia | better-sqlite3 | SQLite (`Microsoft.Data.Sqlite` + Dapper) |

Esta es una diferencia arquitectónica de fondo, no solo de lenguaje: **ya no existe el concepto de "Runtime genérico"**. Cada aplicación generada es un proyecto fuente propio y específico para ese Excel.

## Propósito del software (visión de producto, sin cambios)

Una pyme, contador, taller o área administrativa gestiona su operación en Excel y sufre los problemas clásicos (archivos corruptos, versiones duplicadas, fórmulas rotas, sin trazabilidad). Con GenXExcel, el "configurador" (power user de Excel, no programador) recorre un wizard: importa su Excel, revisa tablas/tipos/relaciones/fórmulas detectadas, ajusta pantallas y reglas, y obtiene una aplicación de escritorio instalable.

**Criterio rector ante cualquier ambigüedad**: la app generada debe comportarse como el configurador esperaría que se comporte su Excel, con las garantías de una base de datos real.

## Alcance: qué es v1 y qué no

Para no tratar las 8 iteraciones como igual de comprometidas:

- **v1 vendible = Iteraciones 0 a 4**: importar un Excel de una o varias hojas, generar app con CRUD, relaciones, backup/auditoría y el subconjunto cerrado de fórmulas. Instalador simple (Inno Setup).
- **Post-validación = Iteraciones 5 a 7**: wizard pulido completo, auto-update (Velopack), firma de código, rendimiento para datasets grandes. Se ejecutan **solo si v1 valida con usuarios reales**.
- **Fuera de v1, documentado como limitación** (no se resuelve mal): `.ods`, macros/VBA, fórmulas fuera de la lista soportada, tablas dinámicas, gráficos.

## Decisiones confirmadas

| Aspecto | Decisión | Por qué |
|---|---|---|
| Lenguaje/runtime | .NET 8 (LTS), C# | LTS hasta nov-2026; ecosistema maduro para codegen (Roslyn) |
| UI de la app generada | **Avalonia UI** (XAML + MVVM, `CommunityToolkit.Mvvm`) + **Material.Avalonia** (tema Material Design) | Multiplataforma, look moderno, sin las limitaciones de MAUI en escritorio. El tema Fluent por defecto quedaba pobre visualmente (sin elevación, tipografía plana); Material.Avalonia restylea los controles estándar (Button, TextBox, DataGrid, etc.) sin tener que armar templates de control a mano |
| UI del Studio | Avalonia UI + Material.Avalonia (mismo tema que la app generada) | Misma tecnología: coherencia y reuso de componentes |
| Arquitectura del proyecto generado | Clean Architecture: `Domain` / `Application` / `Infrastructure` / `Presentation` | Legible para el desarrollador que herede el código |
| Persistencia (app generada) | SQLite local, **Dapper + ADO.NET** (`Microsoft.Data.Sqlite`) | El schema se conoce recién al generar; EF Core no aporta con schema dinámico |
| Persistencia (`.gxproj` del Studio) | **EF Core + SQLite** | El schema del Studio sí es fijo y conocido en compilación. Se incorpora recién cuando el Studio necesite persistir (Iteración 1, no 0) |
| Generación del proyecto | **Híbrida: Scriban (plantillas) + Roslyn (validación)** | Ver justificación abajo |
| Lectura de Excel | **ClosedXML** (MIT) | Lee `.xlsx`, fórmulas, data validations, estilos |
| Motor de fórmulas | **Motor propio acotado**: XLParser (MIT) + evaluador custom, **lista cerrada de funciones** (ver sección propia) | No existe equivalente a HyperFormula en .NET con licencia permisiva |
| Empaquetado v1 | **Inno Setup** sobre `dotnet publish --self-contained` | Simple, probado, sin auto-update. Velopack (auto-update) recién en Iteración 6 si v1 valida |
| Formato de origen v1 | Solo `.xlsx` (Excel nativo, Google Sheets exportado, LibreOffice guardado como xlsx) | No hay lector `.ods` maduro en .NET sin dependencias pesadas |
| Excel de ejemplo real | No hay: el sistema debe ser genérico | Fixtures propios (`fixtures/`) como sustituto |

### Por qué Roslyn "híbrido" y no Roslyn puro

Armar el árbol de sintaxis a mano con `SyntaxFactory` para un proyecto entero es viable pero verboso y de curva alta, para poco beneficio frente a plantillas de texto. El patrón que mejor funciona en la práctica:

1. **Scriban** genera el texto de cada archivo desde el `AppDefinition` (separación modelo/plantilla).
2. **Roslyn** valida y formatea: `CSharpSyntaxTree.ParseText(...).GetRoot().NormalizeWhitespace()` para formato, `CSharpCompilation.Create(...).GetDiagnostics()` para **compilar en memoria antes de escribir a disco**.

Resultado: la garantía de "el proyecto generado siempre compila" sin construir cada `ClassDeclarationSyntax` a mano.

**Nota**: compilar es necesario pero no suficiente — el gate completo de generación es **compila + corre + smoke test CRUD automatizado** (ver Verificación).

## Motor de fórmulas: contrato de v1 (lista cerrada)

El ítem más grande e incierto del plan necesita un límite explícito, no una aspiración. **v1 soporta exactamente estas funciones** (con sus alias en español, que es como las escriben los usuarios hispanohablantes):

| Categoría | Funciones (ES / EN) |
|---|---|
| Lógicas | `SI/IF`, `Y/AND`, `O/OR`, `SI.ERROR/IFERROR` |
| Agregación | `SUMA/SUM`, `PROMEDIO/AVERAGE`, `CONTAR/COUNT`, `CONTARA/COUNTA`, `MIN`, `MAX` |
| Condicionales | `SUMAR.SI/SUMIF`, `CONTAR.SI/COUNTIF` |
| Búsqueda | `BUSCARV/VLOOKUP` (solo coincidencia exacta, 4º arg = FALSO) |
| Fecha | `HOY/TODAY`, `AHORA/NOW`, `AÑO/YEAR`, `MES/MONTH`, `DIA/DAY` |
| Texto | `CONCATENAR/CONCATENATE`, operador `&`, `MAYUSC/UPPER`, `MINUSC/LOWER`, `ESPACIOS/TRIM` |
| Aritmética | `+ - * / ^ %`, comparaciones, referencias de celda y rango dentro de la misma fila/tabla |

**Todo lo que no está en esta tabla es "no soportado" por contrato, no trabajo pendiente.** Comportamiento ante fórmula no soportada (degradación visible, nunca resultado incorrecto silencioso):

1. En el wizard (paso Fórmulas): la columna se marca en amarillo con la fórmula original visible y dos opciones: *convertir a campo manual* o *dejar como texto informativo read-only*.
2. En la app generada: nunca se muestra un valor calculado incorrecto; el campo muestra el último valor importado con un badge "fórmula no migrada".

Ampliar la lista es trabajo de v2, priorizado por telemetría opcional o feedback directo: cada función nueva entra con parser + evaluador + tests de paridad contra Excel (fixture `.xlsx` con casos borde).

## Arquitectura: Studio + Generación + Preview

**Flujo completo:**

1. El configurador importa su Excel en el Studio.
2. El Studio arma un **`AppDefinition`** (modelo en memoria, persistido en el `.gxproj`): tablas, columnas, tipos, relaciones, validaciones, fórmulas, reglas, pantallas, branding. Es **el contrato central del sistema** — versionado, fuertemente tipado, validado al abrir.
3. **Vista previa en vivo** (paso del wizard): ver decisión de preview abajo.
4. Al **Generar**, el pipeline Scriban→Roslyn produce un **`.sln` completo y específico** (no genérico) en un directorio temporal: `Cliente.cs`, `Pedido.cs`, ViewModels concretos, Views `.axaml` por tabla, repositorios concretos.
5. El Studio corre `dotnet build` (gate) y `dotnet publish -c Release --self-contained`.
6. Inno Setup empaqueta → `MiApp-Setup.exe`.
7. El `.sln` generado se guarda en el historial de versiones del `.gxproj` y puede exportarse como **código fuente entregable**.

### Decisión de preview: empezar sin segundo motor de UI

El plan anterior proponía `GenXExcel.UiEngine`, una librería de componentes metadata-driven (`DynamicDataGrid`, `DynamicForm`, etc.) solo para el preview. Eso es **un segundo motor de UI que replica todo lo que hacen las plantillas**, a mantener sincronizado de por vida: cada tipo de campo y regla de UI se implementaría dos veces.

**Decisión v1**: el preview es la **app generada real** — el botón "Vista previa" dispara generación + `dotnet build` + ejecución del proyecto generado en modo sandbox (SQLite temporal con los datos importados). Se acepta la latencia de compilación (~5-15 s estimados).

**Criterio de reversión medible**: si en pruebas con usuarios el ciclo generar-compilar-ver supera consistentemente los **30 segundos** o rompe el flujo del wizard, se construye entonces un `UiEngine` mínimo (solo grilla + formulario, sin paridad completa). No antes: el costo del doble motor se paga solo cuando el dolor es real y medido.

Mitigaciones baratas antes de llegar a eso: reusar el directorio de build entre previews (compilación incremental), preview por tabla en lugar de app completa.

### Capas del proyecto generado

- **Domain**: entidades POCO por tabla, value objects para tipos especiales (dinero, calculados), interfaces de repositorio.
- **Application**: **servicios simples** (sin MediatR/CQRS — el código generado lo hereda un desarrollador cualquiera; cuanto más boring, mejor), DTOs, validadores `FluentValidation` generados desde `validation_rules`.
- **Infrastructure**: repositorios (Dapper + SQL parametrizado sobre identificadores whitelisteados), `FormulaEngineService`, `AuditService`, `BackupService`, migraciones de schema.
- **Presentation (Avalonia)**: Views `.axaml` + ViewModels (`[ObservableProperty]`, `[RelayCommand]`) por tabla; `NavigationService` simple.

### Actualización de una app ya generada

El configurador reimporta/edita en el Studio → nueva versión del `AppDefinition` → el Studio **regenera el proyecto completo** (nunca parchea; el código generado no se edita a mano) → recompila → instalador de actualización. Al ejecutarse en la máquina del cliente:

1. **Backup obligatorio** de la `.db` antes de tocar nada.
2. Migración de schema SQLite por diff: columna nueva → `ALTER TABLE ADD`; columna eliminada → se marca `deprecated` (no se borra data); cambio de tipo → tabla-temporal + copia + swap.
3. Si la migración falla, restaurar backup y abortar con mensaje claro.

### Persistencia — dos regímenes distintos

- **Tablas de sistema del Studio** (`table_definitions`, `app_versions`, …): EF Core + SQLite — schema fijo, conocido en compilación.
- **Tablas de datos del usuario final** (app generada): DDL dinámico vía Dapper/ADO.NET. **Todo identificador de tabla/columna sale exclusivamente de una whitelist derivada de la metadata** — es el vector de inyección SQL del sistema, con tests dedicados.

## Pipeline de importación de Excel (vive en el Studio)

1. **Lectura** (`ClosedXML`): hojas visibles = tablas candidatas; fila 1 = headers; hojas ocultas o con prefijo `_` se ignoran.
2. **Inferencia de tipo por columna**: muestreo de hasta 500 filas + `IXLCell.DataType` + formato numérico → `text` / `number` / `date` / `boolean` / `currency` / `percentage`. Regla de desempate: si ≥90% de las celdas no vacías coinciden en un tipo, gana ese tipo y las discrepancias se reportan en el wizard; si no, `text` (nunca se adivina en silencio).
3. **Data validations nativas** (`IXLDataValidation`) → `validation_rules`: listas desplegables, rangos min/max, fechas.
4. **Detección de relaciones — heurística + confirmación manual obligatoria**: (a) columna `XxxID`/`IdXxx` cuyo nombre coincide con otra hoja; (b) data validation de lista que referencia un rango de otra hoja. La heurística solo **propone**; el wizard siempre pide confirmación ("esta columna referencia a…").
5. **Extracción de fórmulas → reglas**: fórmula con la misma estructura repetida por fila = columna calculada. Parsear con XLParser, normalizar referencias de celda (`C2`) a nombres lógicos de columna (`precio`), registrar dependencias para orden de recálculo.
6. **Hoja CRUD vs hoja reporte**: si >60% de las celdas con fórmula referencian otras hojas → se propone como vista de reporte read-only (confirmable en el wizard).
7. **Reimportación/evolución**: diff de schema presentado en el wizard — columna nueva (ADD), hoja nueva (CREATE), columna ausente (`deprecated`), conflicto de tipo (resolución manual).

## Pantallas guiadas del Studio (wizard)

1. **Bienvenida/proyecto** — nuevo o abrir `.gxproj`.
2. **Importar Excel** — `.xlsx`, drag & drop, progreso visible.
3. **Revisar tablas y campos** — nombre, tipo inferido (editable), celdas discrepantes señaladas.
4. **Revisar relaciones** — propuestas de la heurística, selector visual, confirmación explícita.
5. **Revisar fórmulas** — soportadas (verde) / no soportadas (amarillo, con las dos opciones de degradación).
6. **Diseñar pantallas** — orden/visibilidad de columnas, agrupación de menú, maestro-detalle.
7. **Reglas de negocio** — triggers JSON estructurados interpretados por la capa `Application` (sin scripting arbitrario).
8. **Branding** — nombre, ícono, color primario.
9. **Vista previa** — app generada real en sandbox (ver decisión de preview).
10. **Generar** — exportar `.sln`, compilar + empaquetar `MiApp-Setup.exe`, o "generar actualización" para una app ya distribuida.

## Versionado de las aplicaciones generadas

Cada generación se registra en el `.gxproj`: semver, fecha, **snapshot del `AppDefinition`**, y opcionalmente snapshot del código fuente generado (pesado pero valioso para entrega de código). Pantalla "Historial de versiones": diff legible entre versiones, regenerar el instalador de una versión exacta, exportar su código fuente, restaurar (roll-forward, nunca rollback destructivo de datos).

## Buenas prácticas de ingeniería

- **Calidad**: `Nullable` + `TreatWarningsAsErrors` también en el proyecto generado; `NormalizeWhitespace()`/`dotnet format` en el pipeline; Conventional Commits en el repo del Studio.
- **Contrato**: `AppDefinition` como records C# versionados (`GenXExcel.Shared.Definition`), serializado con `System.Text.Json`, con validación de versión de schema al abrir cualquier `.gxproj`. Es el contrato más crítico: si evoluciona sin disciplina, los proyectos viejos quedan huérfanos.
- **Seguridad**: SQL siempre parametrizado; identificadores dinámicos solo desde whitelist (tests de inyección dedicados); el `AppDefinition` se valida completo antes de generar (es input externo: viene de un Excel ajeno).
- **Robustez de datos**: transacciones en toda escritura multi-paso; `PRAGMA foreign_keys = ON` + `journal_mode = WAL`; backup antes de toda migración.
- **Testing proporcional al riesgo**: xUnit para inferencia de tipos, detector de relaciones, parser/evaluador de fórmulas (paridad contra Excel con fixtures), schema-diff y whitelist SQL. Gate obligatorio de generación: **compila + arranca + smoke test CRUD** (ver Verificación).
- **UX para no técnicos**: cero stack traces visibles; errores en español con "copiar informe de error"; operaciones largas con progreso y cancelación; confirmaciones explícitas antes de acciones irreversibles.

## Estructura del proyecto (monorepo .NET)

```
GenXExcel/
├── GenXExcel.sln
├── src/
│   ├── Studio/
│   │   ├── GenXExcel.Studio.App/          # Avalonia app del Studio (wizard)
│   │   ├── GenXExcel.Studio.Import/       # ClosedXML reader, type-inference,
│   │   │                                  #   relation-detector, formula-extractor, schema-diff
│   │   ├── GenXExcel.Studio.Generation/   # Plantillas Scriban + pipeline Roslyn
│   │   ├── GenXExcel.Studio.Packaging/    # dotnet build/publish wrapper + Inno Setup (Velopack en It.6)
│   │   └── GenXExcel.Studio.Data/         # EF Core sobre .gxproj (se crea en Iteración 1)
│   └── Shared/
│       ├── GenXExcel.Shared.Definition/   # AppDefinition versionado, reglas, validaciones
│       └── GenXExcel.Shared.FormulaEngine/# XLParser + evaluador (lista cerrada v1)
├── templates/                             # Entity.scriban, ViewModel.scriban, View.axaml.scriban,
│                                          #   Repository.scriban, DbContext.scriban, ...
├── fixtures/                              # Excels de prueba/demo (Clientes+Pedidos, Inventario)
├── tests/
│   ├── GenXExcel.Studio.Import.Tests/
│   ├── GenXExcel.Studio.Generation.Tests/ # incluye el gate "el output compila y corre"
│   └── GenXExcel.Shared.FormulaEngine.Tests/
└── generated-output/                      # (gitignored) proyectos generados en desarrollo
```

*(Sin `UiEngine/`: no existe hasta que el criterio de reversión del preview lo justifique.)*

## Roadmap por iteraciones

Estrategia: **validar primero el riesgo técnico central** (Excel → schema → codegen → app corriendo) antes de pulir. Cada iteración cierra con un criterio de aceptación verificable, no con una lista de tareas "casi listas".

### Iteración 0 — Fundaciones
- [ ] `git init` + `.gitignore` (`bin/`, `obj/`, `generated-output/`, `*.db`).
- [ ] Solución .NET 8 con los proyectos base; scaffold Avalonia del Studio (ventana vacía que abre).
- [ ] `GenXExcel.Shared.Definition`: primer `AppDefinition` (records, campo `SchemaVersion`) serializable con `System.Text.Json` + test de round-trip.
- [ ] xUnit corriendo en CI local; `Nullable` + `TreatWarningsAsErrors`.

**Aceptación**: `dotnet build` y `dotnet test` verdes; la ventana del Studio abre.

### Iteración 1 — Núcleo: Excel de una hoja → app generada con CRUD (la iteración que valida o mata el proyecto)
- [ ] Reader ClosedXML: hoja única, headers, filas.
- [ ] Inferencia de tipos + tests (vacíos, tipos mezclados, regla del 90%).
- [ ] Primeras plantillas Scriban: entidad + repositorio Dapper + ViewModel + View Avalonia con CRUD.
- [ ] Pipeline Roslyn: compilación en memoria como gate.
- [ ] `dotnet build` real del proyecto en disco + smoke test automatizado: la app arranca, inserta, edita y borra un registro (headless o UI-automation básica).
- [ ] Flujo mínimo end-to-end en el Studio: elegir `.xlsx` → revisar columnas/tipos → Generar → app corriendo.
- [ ] 1-2 fixtures de demo.
- [ ] Instalador Inno Setup; **probar en VM limpia sin .NET instalado**.

**Aceptación**: desde un `.xlsx` simple, en una VM limpia, instalar y operar la app generada (alta/edición/baja persisten tras reiniciarla).

### Iteración 2 — Confianza en los datos
- [ ] Backup automático de la `.db` con timestamp + rotación (en la app generada).
- [ ] `audit_log` en cada create/update/delete + vista de historial por registro.
- [ ] Soft-delete + papelera restaurable.
- [ ] Errores en español + "copiar informe de error" (`Serilog`, sink de archivo).

**Aceptación**: borrar un registro, restaurarlo desde la papelera, ver su historial completo en auditoría.

### Iteración 3 — Múltiples hojas + relaciones
- [ ] Detección multi-tabla; relation-detector + tests.
- [ ] Confirmación manual de relaciones en el wizard.
- [ ] FKs reales en el DDL; plantillas para dropdown de relación y vista maestro-detalle; navegación multi-tabla generada.

**Aceptación**: fixture Clientes+Pedidos → dropdown de cliente en pedidos, maestro-detalle navegable, integridad referencial efectiva (no se puede borrar un cliente con pedidos sin decisión explícita).

### Iteración 4 — Motor de fórmulas (lista cerrada) + export — cierra v1
- [ ] Parser XLParser + evaluador para **exactamente la lista de la sección "Motor de fórmulas"**.
- [ ] formula-extractor + tests (celda→columna lógica, grafo de dependencias, orden de recálculo).
- [ ] Recálculo transaccional al guardar, generado en la capa `Application` de cada app.
- [ ] Badge de desglose del cálculo en la UI generada.
- [ ] Degradación visible según el contrato (amarillo en wizard, badge en app).
- [ ] Export de tabla/app completa a `.xlsx` (ClosedXML writer).
- [ ] Tests de paridad contra Excel: fixture con cada función soportada y sus casos borde.

**Aceptación**: Excel con `total = cantidad * precio` y un `BUSCARV` → editar desde la app recalcula correctamente; una fórmula fuera de la lista degrada visiblemente; el export `.xlsx` reabre fiel en Excel. **Con esto, v1 está completo.**

---
*Las iteraciones 5-7 se comprometen recién cuando v1 valide con usuarios reales.*

### Iteración 5 — Wizard completo del Studio
- [ ] Los 10 pasos del wizard pulidos de punta a punta.
- [ ] Motor de triggers JSON + validadores `FluentValidation` generados desde `validation_rules`.
- [ ] Detección hoja CRUD vs reporte.
- [ ] Guardar/abrir `.gxproj` con validación de versión de schema.

### Iteración 6 — Empaquetado y versionado serios
- [ ] Migrar a Velopack (auto-update) o confirmar Inno Setup, según feedback de v1.
- [ ] Tabla `app_versions` en `.gxproj` (snapshots, semver, notas, diff).
- [ ] Pantalla "Historial de versiones" completa.
- [ ] Flujo "generar actualización" + migración segura con backup en la máquina del cliente.

**Aceptación (crítica)**: generar `MiApp-Setup.exe`, instalar en VM limpia, cargar datos, generar una actualización con schema cambiado, aplicarla, confirmar que los datos sobreviven y existe el backup previo.

### Iteración 7 — Rendimiento, pulido y release
- [ ] Paginación/virtualización en las grillas generadas para datasets grandes (>10k filas).
- [ ] Búsqueda global (FTS5 de SQLite).
- [ ] Onboarding de primer uso del Studio (tour sobre fixtures demo).
- [ ] Firma de código Authenticode — **decidir y presupuestar el certificado (~300-500 USD/año, o Azure Trusted Signing ~10 USD/mes) al inicio de esta iteración**, no al final: sin firma, SmartScreen bloquea instaladores de editores desconocidos y eso mata la primera impresión del producto.
- [ ] Checklist de release: smoke tests en VM limpia (Studio + app generada), tag, changelog.

## Riesgos técnicos principales

| # | Riesgo | Mitigación |
|---|---|---|
| 1 | **Cobertura del motor de fórmulas**: sin HyperFormula equivalente, el subconjunto es chico | Lista cerrada por contrato (no "pendiente"); degradación visible siempre; paridad contra Excel testeada por fixture |
| 2 | **Que el código generado siempre compile y corra**: garantía central del producto | Gate triple (Roslyn compila en memoria + `dotnet build` + smoke test CRUD) antes de cualquier empaquetado; fixtures de regresión |
| 3 | **Evolución del `AppDefinition`**: sin disciplina, proyectos viejos quedan incompatibles | `SchemaVersion` desde Iteración 0; validación al abrir; migradores de schema del contrato cuando cambie |
| 4 | **Latencia de preview** (compilar en cada vista previa) | Compilación incremental + preview por tabla; umbral medible de 30 s para decidir si se construye un UiEngine mínimo |
| 5 | **Inyección SQL vía identificadores dinámicos** | Whitelist estricta desde metadata + tests de inyección dedicados |
| 6 | **Migraciones de schema dinámico en SQLite** | ADD directo / `deprecated` / tabla-temporal+copia+swap; backup previo obligatorio; restauración automática si falla |
| 7 | **Heurística de relaciones falible** | Solo propone; confirmación manual siempre |
| 8 | **Ecosistema joven** (Avalonia, empaquetado .NET self-contained) | Instalador en VM limpia validado ya en Iteración 1, no al final |
| 9 | **Alcance vs capacidad de ejecución**: es un plan de producto, no de sprint | Corte explícito v1 = Iteraciones 0-4; el resto condicionado a validación con usuarios |

## Verificación

- **Continuo**: `dotnet test` verde en cada commit.
- **Gate de generación (siempre)**: compila en memoria (Roslyn) → `dotnet build` sin warnings → smoke test automatizado (la app arranca y el CRUD persiste).
- **Iteración 1 (crítica)**: `.xlsx` simple → app instalada y operando en VM limpia.
- **Iteración 3**: Clientes+Pedidos → FK dropdown, maestro-detalle, integridad referencial.
- **Iteración 4 (cierra v1)**: recálculo de fórmulas al editar; degradación visible; export `.xlsx` fiel.
- **Iteración 6 (crítica)**: ciclo completo de actualización con schema cambiado y datos sobreviviendo.
