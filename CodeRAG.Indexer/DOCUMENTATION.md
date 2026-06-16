# CodeRAG.Indexer

Herramienta de indexación semántica de código C# legado. Analiza proyectos .NET (incluyendo .NET Framework 4.x), extrae chunks de código a nivel de método, genera embeddings vectoriales y los almacena en Qdrant para su posterior consulta via RAG.

---

## Estado actual — dónde quedamos

> Esta sección es el punto de entrada para retomar el proyecto en una nueva sesión.

### Lo que está funcionando

- Pipeline completo ejecutado con éxito contra `C:\citiShob\Main-Global`
- 28,340 archivos `.cs` procesados → 95,716 chunks generados → 95,546 indexados en Qdrant
- 350,605 graph edges construidos
- Colección `code_chunks_bge-m3` pendiente de primera corrida (ver abajo)

### Corrida de referencia (nomic-embed-text, ya ejecutada)

```json
{
  "RoslynFilesProcessed": 27800,
  "ChunksGenerated": 95716,
  "GraphEdges": 350605,
  "IndexedVectors": 95546,
  "FailedVectors": 170
}
```

Los 170 fallos son chunks con código muy largo que excede el límite de contexto del modelo. No es crítico.

### Decisiones de arquitectura tomadas (no revertir sin razón)

| Decisión | Motivo |
|----------|--------|
| Abandonar `MSBuildWorkspace` (Roslyn semántico) | No soporta .NET 4.8 — falla silenciosamente o devuelve compilaciones sin símbolos |
| Usar `CSharpSyntaxTree.ParseText` (sintáctico puro) | Funciona con cualquier versión de .NET, sin dependencias de MSBuild |
| Eliminar filtro de URLs en `FileCrawler.IsValidCsproj` | El xmlns estándar de MSBuild `http://schemas.microsoft.com/...` descartaba todos los `.csproj` legados |
| Modelo configurable via `appsettings.json` | Cambiar de modelo = 2 líneas en config, sin tocar código |
| Colección Qdrant configurable a tres niveles (CLI > config > derivada del modelo) | Permite colecciones separadas por solución sin afectar el codebase principal; sigue siendo automático si no se configura nada |
| Estado incremental por colección (`index_state_{colección}.json`) | Cada colección lleva su propio historial incremental — sin interferencia entre corridas de distintas colecciones |
| `StateEntry { Hash, File }` en el state store | El campo `File` permite scopear la purga de chunks a directorios específicos en corridas parciales |
| `--include` para corridas parciales | Re-indexar un módulo sin borrar los chunks de otros módulos ya indexados en la misma colección |
| `Project` inferido desde `.csproj` más cercano en el árbol | Sin MSBuild, se sube por directorios hasta encontrar el `.csproj` |

### Archivos excluidos del build (conservados en disco, no borrar)

- `RoslynSolutionLoader.cs` — reemplazado por `RoslynSyntaxAnalyzer.cs`
- `FileBasedAnalyzer.cs` — reemplazado por `RoslynSyntaxAnalyzer.cs`
- `WcfAnalyzer.cs` — dependía de `MSBuildWorkspace`
- `WpfAnalyzer.cs` — dependía de `MSBuildWorkspace`

### Próximo paso inmediato

**Re-indexar con `bge-m3`** — la colección `code_chunks_bge-m3` todavía no existe.
Pasos:
1. Confirmar que Ollama tiene `bge-m3` cargado: `ollama list`
2. Correr el indexer: `dotnet run` (el `appsettings.json` ya apunta a `bge-m3` y dimensión 1024)
3. La colección se crea automáticamente en Qdrant
4. La corrida anterior con `nomic-embed-text` (colección `code_chunks`) puede coexistir o borrarse desde el dashboard de Qdrant

### Después de re-indexar — app web RAG

Se acordó construir una app web ASP.NET Core con:
- Registro de usuario por email → código de verificación enviado al email → login sin password (magic link style)
- Query RAG: pregunta del usuario → embedding con `bge-m3` → búsqueda en Qdrant → contexto pasado a `qwen2.5` → respuesta en lenguaje natural
- Corre en la misma máquina con VRAM, accesible por red local al equipo
- El proyecto web va en una solución separada dentro de `c:\Source\legacyApp\`

---

## Configuración (`appsettings.json`)

```json
{
  "Indexer": {
    "RootPath": "C:\\citiShob\\Main-Global",
    "Ollama": {
      "BaseUrl": "http://localhost:11434",
      "EmbeddingModel": "bge-m3",
      "VectorSize": 1024
    },
    "Qdrant": {
      "Host": "localhost",
      "Port": 6334,
      "Collection": ""
    }
  }
}
```

| Campo | Comportamiento |
|-------|---------------|
| `Qdrant:Collection` vacío o ausente | El nombre de colección se deriva del modelo: `code_chunks_{EmbeddingModel}` |
| `Qdrant:Collection` con valor | Usa ese nombre de colección como predeterminado para todas las corridas |

Para cambiar de modelo: modificar `EmbeddingModel` y `VectorSize`. La nueva corrida crea una colección nueva automáticamente sin afectar la anterior.

### Argumentos de línea de comandos

```
CodeRAG.Indexer.exe [rootPath] [--include dir] [--collection nombre]
```

| Argumento | Descripción |
|-----------|-------------|
| `rootPath` | Directorio raíz a indexar. Si se omite, usa `Indexer:RootPath` de `appsettings.json` |
| `--include dir` | Limita la corrida a ese directorio (repetible). Ver [Corrida parcial](#corrida-parcial---include) |
| `--collection nombre` | Nombre de colección Qdrant. Sobreescribe `appsettings.json` y el valor derivado del modelo |

**Resolución de colección (en orden de prioridad):**

1. `--collection <nombre>` en CLI
2. `Indexer:Qdrant:Collection` en `appsettings.json` (si no está vacío)
3. Derivado del modelo: `code_chunks_{EmbeddingModel}`

**Ejemplos:**

```
# Corrida completa, colección derivada del modelo
CodeRAG.Indexer.exe

# Root explícito
CodeRAG.Indexer.exe C:\Source\MiApp

# Colección explícita por CLI
CodeRAG.Indexer.exe --collection code_chunks_tasks

# Corrida parcial sobre un directorio, en una colección específica
CodeRAG.Indexer.exe --include C:\Source\MiApp\Modules\Tasks --collection code_chunks_tasks

# Varios directorios incluidos
CodeRAG.Indexer.exe --include C:\Source\MiApp\Modules\Dispatch ^
                    --include C:\Source\MiApp\Modules\Units
```

---

## Arquitectura general

```
appsettings.json + args CLI
    └── IndexerConfig + resolución de colección efectiva

FileCrawler
    └── Descubre .sln / .csproj / .cs
        Filtrado opcional por --include dirs

RoslynSyntaxAnalyzer
    └── CSharpSyntaxTree.ParseText por cada .cs
        Sin MSBuild — compatible con .NET 4.8 legado
        Project inferido desde .csproj más cercano

CodeGraphBuilder
    └── Construye grafo de llamadas entre métodos (350K+ edges)

CodeChunkEmbeddingBuilder
    └── Formatea texto estructurado para embedding

EmbeddingService
    └── Ollama → float[VectorSize] (configurable)

IndexStateStore
    └── index_state_{colección}.json — StateEntry { Hash, File } por chunk
        DetectDeleted scopeable a --include dirs

IndexWorker
    └── Skip si no cambió / Upsert si cambió / Delete si desapareció

QdrantService
    └── Colección resuelta en Program.cs (CLI > config > derivada del modelo)
        Coseno — crea si no existe
```

---

## Pipeline de ingesta (`Program.cs`)

| Paso | Descripción |
|------|-------------|
| 1. Config | Lee `appsettings.json` → `IndexerConfig` |
| 2. Args | Parsea `rootPath`, `--include dirs`, `--collection nombre` |
| 3. Resolve | Determina colección efectiva: CLI > config > derivada del modelo |
| 4. Crawl | Descubre `.cs` bajo `rootPath`, filtrado por `--include` si aplica |
| 5. Syntax | Analiza cada `.cs` con `RoslynSyntaxAnalyzer` |
| 6. Graph | Construye aristas de llamadas (`CodeEdge`) |
| 7. Purge | Detecta chunks eliminados con scope de `--include` dirs; borra de Qdrant |
| 8. Index | Por cada chunk: skip / embed+upsert según hash |
| 9. Save state | Persiste `index_state_{colección}.json` |
| 10. Export | Escribe `chunks.json` + `ingestion-report.json` |

### Corrida completa vs. parcial

**Corrida completa** (sin `--include`):
- `FileCrawler` devuelve todos los `.cs` bajo `rootPath`.
- `DetectDeleted` compara todos los IDs del state store contra los de la corrida — los que faltan se borran de Qdrant.

**Corrida parcial** (`--include dir`):
- `FileCrawler` devuelve solo `.cs` cuya ruta comienza con alguno de los directorios incluidos.
- `DetectDeleted` limita los candidatos a borrado a los chunks cuyo campo `File` cae dentro de esos directorios.
- Los chunks de todos los demás módulos **permanecen intactos** en Qdrant y en el state store.

---

## Componentes

### `RoslynSyntaxAnalyzer`
**Namespace:** `CodeRAG.Indexer.Roslyn`

Analiza archivos `.cs` con `CSharpSyntaxTree.ParseText`. Sin MSBuildWorkspace, sin compilación, sin SemanticModel.

**Archivos ignorados:** `*.Designer.cs`, `*.g.cs`, `*.generated.cs`, `*.g.i.cs`, `Reference.cs`

**Por cada método extrae:**
- Namespace via `BaseNamespaceDeclarationSyntax` ancestors
- Clase base e interfaces (heurística: primer tipo sin prefijo `I` = clase base)
- Atributos de clase y método
- Invocaciones via `InvocationExpressionSyntax` (nombre simple)
- `Project` inferido subiendo por directorios hasta encontrar un `.csproj`
- Firma construida desde AST, `IsAsync`, `LinesOfCode`, código fuente completo

**Sin SemanticModel no puede:** resolver tipos a FQN, resolver llamadas a nombres calificados.

---

### `FileCrawler`
**Namespace:** `CodeRAG.Indexer.Crawling`

```
Crawl(rootPath, includeDirs = null) → CrawlResult
```

- `includeDirs` es una lista de rutas absolutas. Cuando se proporciona, solo se devuelven archivos `.cs` cuya ruta comienza con alguno de esos directorios (`StartsWith`, case-insensitive).
- Si `includeDirs` es `null`, se devuelven todos los archivos encontrados bajo `rootPath` (comportamiento de corrida completa).

**Exclusiones siempre activas:** `bin`, `obj`, `.vs`, `.git`, `packages`, `node_modules`, `TestResults`

Un `.csproj` es válido si contiene `<Project` — el filtro de URLs fue eliminado (rompía proyectos .NET Framework).

---

### `EmbeddingService`
**Namespace:** `CodeRAG.Indexer.Vector`

Endpoint y modelo desde `OllamaConfig`. Sin hardcodear nada.

---

### `QdrantService`
**Namespace:** `CodeRAG.Indexer.Vector`

```
QdrantService(config, collectionName)
```

El nombre de colección se recibe ya resuelto desde `Program.cs` — `QdrantService` no lo deriva internamente. Esto permite pasar cualquier nombre sin acoplar la lógica de resolución al servicio.

- `CollectionName` — propiedad pública; impresa en el log de inicio.
- `InitializeAsync(vectorSize)` — crea la colección si no existe (distancia Coseno).
- `UpsertAsync(id, vector, chunk)`
- `DeleteAsync(id)` — para purge incremental.

**Payload almacenado:** `id`, `project`, `file`, `namespace`, `class`, `base_type`, `method`, `signature`, `return_type`, `code`, `interfaces`, `attributes`, `parameters`, `called_methods`

---

### `IndexStateStore`
**Namespace:** `CodeRAG.Indexer.State`

```
IndexStateStore(collectionName)
```

- **Archivo:** `index_state_{collectionName}.json` (nombre saneado: `/` y `:` → `-`, minúsculas).  
  Cada colección lleva su propio archivo de estado — sin interferencia entre corridas de colecciones distintas.
- **Valor almacenado:** `StateEntry { Hash, File }` en lugar del hash simple anterior.  
  `File` contiene la ruta absoluta del archivo fuente del chunk; es necesario para scopear la purga en corridas parciales.

**API:**

| Método | Descripción |
|--------|-------------|
| `GetHash(chunkId)` | Devuelve el hash previo del chunk, o `null` si es nuevo |
| `Set(chunkId, contentHash, file)` | Registra o actualiza el entry del chunk |
| `Remove(chunkId)` | Elimina el entry del chunk |
| `DetectDeleted(currentIds, includeDirs = null)` | Devuelve IDs que ya no existen en el código fuente. Con `includeDirs`: solo considera candidatos cuyo `File` cae dentro de esos directorios (corrida parcial). Sin `includeDirs`: todos los IDs faltantes (corrida completa) |
| `Save()` | Persiste el diccionario a disco como JSON |

**Migración automática desde formato anterior** (solo hash como string): si el archivo existe en el formato antiguo `{ "id": "hexhash" }`, se convierte automáticamente a `{ "id": { "Hash": "...", "File": "" } }` con `File` vacío. Los `File` se rellenan en la siguiente corrida que procese cada archivo.

> **Nota de actualización:** el archivo de estado fue renombrado de `index_state_{modelo}.json` a `index_state_{colección}.json` (ej. de `index_state_bge-m3.json` a `index_state_code_chunks_bge-m3.json`). La primera corrida con la versión actualizada re-indexará todo — los datos en Qdrant no se pierden, solo se re-generan los embeddings por upsert.

---

### `IndexWorker`
**Namespace:** `CodeRAG.Indexer.Pipeline`

Orquesta el procesamiento incremental completo:
- `ProcessAsync(chunk)` — skip si hash no cambió; embed+upsert si cambió. Registra `Set(chunkId, contentHash, chunk.File)` en el state store.
- `PurgeDeletedAsync(currentIds, includeDirs = null)` — detecta chunks eliminados via `IndexStateStore.DetectDeleted` (con scope opcional de `includeDirs`) y los borra de Qdrant.
- Contadores públicos: `Indexed`, `Skipped`, `Deleted`, `Failed`

---

### `CodeChunkEmbeddingBuilder`
**Namespace:** `CodeRAG.Indexer.Vector`

Formato del texto enviado a Ollama:
```
PROJECT / NAMESPACE / CLASS / BASE TYPE / INTERFACES / ATTRIBUTES /
METHOD / SIGNATURE / RETURN TYPE / PARAMETERS / CALLS / CODE
```
Máximo 50 llamadas. Normaliza saltos de línea y tabs.

---

### `CodeChunk`
**Namespace:** `CodeRAG.Indexer.Models`

| Campo | Descripción |
|-------|-------------|
| `Id` | SHA256(`file\|class\|signature`) |
| `Project` | Inferido desde `.csproj` más cercano |
| `File` | Ruta física |
| `Namespace` | Namespace completo |
| `ClassName` / `FullyQualifiedClassName` | Simple y calificado |
| `MethodName` / `FullyQualifiedMethodName` | Simple y calificado |
| `Signature` | Firma completa desde AST |
| `ReturnType` / `Parameters` | Tipo de retorno y parámetros |
| `BaseType` / `Interfaces` / `Attributes` | Herencia y decoradores |
| `IsAsync` / `LinesOfCode` | Métricas del método |
| `SourceCode` | Código fuente completo |
| `CalledMethods` | Invocaciones detectadas (nombres simples) |
| `EmbeddingText` | Generado por `CodeChunkEmbeddingBuilder` antes del upsert |

---

### `ChunkIdGenerator`
**Namespace:** `CodeRAG.Indexer.Utils`

`SHA256(file | className | signature)` → HEX string

---

### `IngestionReport`
**Namespace:** `CodeRAG.Indexer.Models`

| Grupo | Campos |
|-------|--------|
| Discovery | `SolutionsFound` |
| Syntax | `RoslynFilesProcessed` |
| Pipeline | `ChunksGenerated`, `GraphEdges` |
| Vector DB | `IndexedVectors`, `FailedVectors` |

---

## Dependencias NuGet

| Paquete | Versión | Uso |
|---------|---------|-----|
| `Microsoft.CodeAnalysis.CSharp` | 4.12.0 | Parser sintáctico |
| `Microsoft.Extensions.Configuration` | 9.0.0 | Lectura de config |
| `Microsoft.Extensions.Configuration.Binder` | 9.0.0 | `Get<T>()` |
| `Microsoft.Extensions.Configuration.Json` | 9.0.0 | `appsettings.json` |
| `Qdrant.Client` | 1.18.1 | Cliente gRPC Qdrant |

**Runtime:** .NET 9.0 — x64

---

## Requisitos de infraestructura

| Servicio | Puerto | Notas |
|----------|--------|-------|
| Ollama | 11434 (HTTP) | Modelos: `bge-m3` (embedding), `qwen2.5` (LLM para la app web) |
| Qdrant | 6334 (gRPC) | Colección creada automáticamente |

---

## Archivos de salida

| Archivo | Contenido |
|---------|-----------|
| `chunks.json` | Todos los `CodeChunk` generados |
| `ingestion-report.json` | Métricas de la ejecución |
| `index_state_{colección}.json` | Estado incremental por colección (ej. `index_state_code_chunks_bge-m3.json`) |

El state store usa el nombre de la colección efectiva — si se usan varias colecciones, cada una genera su propio archivo.

---

## Flujo de datos

```
appsettings.json + args CLI (rootPath, --include, --collection)
  │
  ├── Resolver colección efectiva (CLI > config > derivada del modelo)
  │
  ▼
rootPath → FileCrawler(includeDirs?) → .cs files (filtrados si --include)
  │
  ▼
RoslynSyntaxAnalyzer (ParseText, sin MSBuild)
  │
  ▼
allChunks[] ──→ CodeGraphBuilder → edges[]
  │
  ▼
IndexWorker.PurgeDeletedAsync(currentIds, includeDirs?)
  │   └── IndexStateStore.DetectDeleted — scope a includeDirs si aplica
  │       → borra de QdrantService solo los chunks eliminados del scope
  │
  ▼
IndexWorker.ProcessAsync(chunk)   ← skip / embed+upsert según hash
  │         │                        Set(id, hash, file) en state store
  │         ▼
  │   EmbeddingService (Ollama)
  │         │
  │         ▼
  │   QdrantService (colección efectiva)
  │
  ▼
IndexStateStore.Save() → index_state_{colección}.json
  │
  ▼
chunks.json + ingestion-report.json
```

---

## Limitaciones conocidas

- Granularidad a nivel de **método individual** — preguntas conceptuales amplias recuperan métodos sueltos. Para mejorar el retrieval en queries de alto nivel se puede expandir contexto via `CodeEdge` en el lado del query (pendiente, en la app web).
- `CalledMethods` son nombres simples sin FQN — `CodeGraphBuilder` compensa cruzando contra el índice de chunks.
- El campo `Project` usa heurística de directorio — en repositorios con estructura no estándar puede quedar vacío.
