# Documentación técnica — CodeRAG

> Solución .NET 9 compuesta por dos proyectos independientes: `CodeRAG.Indexer` (ingesta) y `CodeRAG.Web` (consulta). Ver [README.md](./README.md) para la guía de usuario de la aplicación web.

---

## Tabla de contenido

1. [Visión general de la solución](#1-visión-general-de-la-solución)
2. [CodeRAG.Indexer](#2-coderagindexer)
   - 2.1 [Arquitectura](#21-arquitectura)
   - 2.2 [Componentes](#22-componentes)
   - 2.3 [Pipeline de ingesta](#23-pipeline-de-ingesta)
   - 2.4 [Configuración](#24-configuración)
3. [CodeRAG.Web](#3-coderagweb)
   - 3.1 [Arquitectura](#31-arquitectura)
   - 3.2 [Estructura de carpetas](#32-estructura-de-carpetas)
   - 3.3 [Almacenamiento de datos](#33-almacenamiento-de-datos)
   - 3.4 [Flujo de autenticación](#34-flujo-de-autenticación)
   - 3.5 [Flujo RAG](#35-flujo-rag)
   - 3.6 [Servicios](#36-servicios)
   - 3.7 [Soporte bilingüe](#37-soporte-bilingüe-español--inglés)
   - 3.8 [Configuración — appsettings.json](#38-configuración--appsettingsjson)
4. [Dependencias externas](#4-dependencias-externas)
5. [Dependencias NuGet](#5-dependencias-nuget)
6. [CodeRAG.Indexer — Ejecución de la ingesta](#6-coderagindexer--ejecución-de-la-ingesta)
7. [Solución de problemas comunes](#7-solución-de-problemas-comunes)
8. [Guía de extensión: FAQ completo](#8-guía-de-extensión-faq-completo)

---

## 1. Visión general de la solución

```
CodeRAG.sln
├── CodeRAG.Indexer/      Consola .NET 9 — analiza código C# y lo indexa en Qdrant
└── CodeRAG.Web/          ASP.NET Core MVC (.NET 9) — chat RAG + autenticación + FAQ
```

Ambos proyectos comparten infraestructura local:

- **Ollama** — genera embeddings (`bge-m3`) y respuestas de chat (`qwen2.5`).
- **Qdrant** — base de datos vectorial donde se guardan los fragmentos de código indexados.

El flujo típico es: primero se ejecuta `CodeRAG.Indexer` sobre el codebase legacy a documentar; luego los usuarios consultan ese código desde `CodeRAG.Web`.

---

## 2. CodeRAG.Indexer

Analiza proyectos .NET (incluyendo .NET Framework 4.x legado), extrae chunks de código a nivel de método, genera embeddings vectoriales y los almacena en Qdrant.

### 2.1 Arquitectura

```
appsettings.json + args CLI
    └── IndexerConfig + resolución de colección efectiva

FileCrawler
    └── Descubre .sln / .csproj / .cs — filtrado opcional por --include dirs

RoslynSyntaxAnalyzer
    └── CSharpSyntaxTree.ParseText por cada .cs
        Sin MSBuild — compatible con .NET Framework legado
        Project inferido desde el .csproj más cercano

CodeGraphBuilder
    └── Construye grafo de llamadas entre métodos

CodeChunkEmbeddingBuilder
    └── Formatea texto estructurado para embedding

EmbeddingService
    └── Ollama → float[VectorSize]

IndexStateStore
    └── index_state_{colección}.json — StateEntry { Hash, File } por chunk

IndexWorker
    └── Skip si no cambió / Upsert si cambió / Delete si desapareció

QdrantService
    └── Colección resuelta en Program.cs (CLI > config > derivada del modelo)
```

**Decisión clave:** se usa `CSharpSyntaxTree.ParseText` (análisis sintáctico puro) en lugar de `MSBuildWorkspace`, porque este último no soporta de forma confiable proyectos .NET Framework 4.8 legados (falla silenciosamente o devuelve compilaciones sin símbolos). La contrapartida es que, sin `SemanticModel`, no se pueden resolver tipos a nombre completamente calificado ni llamadas a métodos sobrecargados con precisión — `CodeGraphBuilder` compensa cruzando nombres simples contra el índice de chunks.

### 2.2 Componentes

| Componente | Responsabilidad |
|---|---|
| `FileCrawler` | Descubre archivos `.cs`, excluye siempre `bin`, `obj`, `.vs`, `.git`, `packages`, `node_modules`, `TestResults`. Con `includeDirs` limita el resultado a esos subdirectorios. |
| `RoslynSyntaxAnalyzer` | Por cada método extrae namespace, clase base/interfaces, atributos, invocaciones, firma, `IsAsync`, líneas de código y código fuente. Ignora `*.Designer.cs`, `*.g.cs`, `*.generated.cs`, `*.g.i.cs`, `Reference.cs`. |
| `CodeGraphBuilder` | Construye las aristas (`CodeEdge`) del grafo de llamadas entre métodos. |
| `EmbeddingService` | Llama a Ollama (`/api/embeddings`) para generar el vector de cada chunk. |
| `QdrantService` | Crea la colección (distancia coseno) si no existe; expone `UpsertAsync` / `DeleteAsync`. El nombre de colección se resuelve en `Program.cs`, no dentro del servicio. |
| `IndexStateStore` | Persiste `index_state_{colección}.json` con `{ Hash, File }` por chunk. Permite detectar cambios y, en corridas parciales, limitar la purga de borrados al scope de `--include`. |
| `IndexWorker` | Orquesta el procesamiento incremental: `ProcessAsync` (skip/upsert) y `PurgeDeletedAsync` (borrado scopeado). Contadores: `Indexed`, `Skipped`, `Deleted`, `Failed`. |
| `CodeChunkEmbeddingBuilder` | Serializa cada chunk a texto estructurado (`PROJECT / NAMESPACE / CLASS / ... / CODE`, máx. 50 llamadas) antes de enviarlo a Ollama. |
| `ChunkIdGenerator` | `SHA256(file\|className\|signature)` → ID único del chunk. |

**Archivos conservados pero excluidos del build** (`RoslynSolutionLoader.cs`, `FileBasedAnalyzer.cs`, `WcfAnalyzer.cs`, `WpfAnalyzer.cs`): dependían de `MSBuildWorkspace` y fueron reemplazados por `RoslynSyntaxAnalyzer`. Se mantienen en el repositorio como referencia histórica.

### 2.3 Pipeline de ingesta

| Paso | Descripción |
|---|---|
| 1. Config | Lee `appsettings.json` → `IndexerConfig` |
| 2. Args | Parsea `rootPath`, `--include dirs`, `--collection nombre` |
| 3. Resolve | Determina colección efectiva: CLI > config > derivada del modelo |
| 4. Crawl | Descubre `.cs` bajo `rootPath`, filtrado por `--include` si aplica |
| 5. Syntax | Analiza cada `.cs` con `RoslynSyntaxAnalyzer` |
| 6. Graph | Construye aristas de llamadas |
| 7. Purge | Detecta chunks eliminados (con scope de `--include`) y los borra de Qdrant |
| 8. Index | Por cada chunk: skip / embed + upsert según hash |
| 9. Save state | Persiste `index_state_{colección}.json` |
| 10. Export | Escribe `chunks.json` + `ingestion-report.json` |

### 2.4 Configuración

```json
{
  "Indexer": {
    "RootPath": "C:\\Source\\MiApp",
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

Si `Qdrant:Collection` está vacío, el nombre de colección se deriva del modelo: `code_chunks_{EmbeddingModel}`. Cambiar de modelo (`EmbeddingModel` + `VectorSize`) crea automáticamente una colección nueva sin afectar la anterior.

---

## 3. CodeRAG.Web

Aplicación web MVC (.NET 9) para consultar el codebase legacy mediante lenguaje natural, usando modelos locales de Ollama y búsqueda semántica sobre Qdrant.

### 3.1 Arquitectura

```
Browser
   │
   ▼
ASP.NET Core MVC (CodeRAG.Web)
   │
   ├── AccountController  → Autenticación (registro / verificación / login / logout)
   ├── ChatController     → Consulta RAG (pregunta → embedding → Qdrant → Ollama → respuesta)
   ├── FaqController      → CRUD de ítems FAQ
   ├── CultureController  → Cambio de idioma (escribe cookie de cultura)
   └── HomeController     → Redirección al punto de entrada correcto
   │
   ├── UserStore          → Gestión de usuarios (JSON, disco)
   ├── AuthService         → Generación y validación de códigos OTP (memoria)
   ├── EmailService        → Envío de emails mediante SMTP (MailKit)
   ├── RagService          → Embedding + búsqueda Qdrant + generación Ollama
   └── FaqStore            → Persistencia de ítems FAQ (JSON, disco)
   │
   ├── Ollama              → LLM y embedding local (HTTP, puerto 11434)
   └── Qdrant              → Base de datos vectorial (gRPC, puerto 6334)
```

**Stack:**

- Runtime: .NET 9 / ASP.NET Core MVC
- UI: Bootstrap 5.3 + Bootstrap Icons (CDN)
- Autenticación: Cookie authentication (sin ASP.NET Identity)
- Localización: ASP.NET Core Localization (`IStringLocalizer`, `.resx`, cookie de cultura)
- LLM / Embedding: Ollama (local)
- Vector DB: Qdrant (local)
- Email: MailKit / MimeKit (SMTP)
- Persistencia de usuarios y FAQ: archivos JSON locales

### 3.2 Estructura de carpetas

```
CodeRAG.Web/
├── Controllers/
│   ├── AccountController.cs     # Registro, verificación OTP, login, logout
│   ├── ChatController.cs        # Página de chat RAG
│   ├── CultureController.cs     # Cambio de idioma (SetLanguage → cookie)
│   ├── FaqController.cs         # CRUD de FAQ
│   └── HomeController.cs        # Redirección de raíz
│
├── Models/
│   ├── ApplicationUser.cs       # Entidad de usuario
│   ├── FaqItem.cs               # Entidad FAQ
│   ├── AppModels.cs             # ChatMessage, CodeChunkResult, RagResponse
│   ├── SharedResource.cs        # Clase marcador para localización compartida
│   └── ViewModels/               # RegisterVM, LoginVM, VerifyVM, ChatVM, FaqCreateVM, FaqEditVM
│
├── Resources/                    # SharedResource.resx (es) / SharedResource.en.resx (en)
│
├── Services/
│   ├── AuthService.cs            # OTP en memoria
│   ├── EmailService.cs           # Envío de emails (MailKit)
│   ├── UserStore.cs              # Usuarios: CRUD + hashing + JSON
│   ├── FaqStore.cs               # FAQ: CRUD + JSON
│   └── RagService.cs             # Embedding → Qdrant → Ollama → respuesta
│
├── Configuration/
│   └── CodeRagConfig.cs          # Clases de configuración tipada
│
├── Views/                        # Account/, Chat/, Faq/, Shared/_Layout.cshtml
│
├── Data/                         # Generado en ejecución — no versionar
│   ├── users.json
│   └── faq.json
│
├── appsettings.json
├── appsettings.Development.json
└── Program.cs                    # Bootstrap de la aplicación
```

### 3.3 Almacenamiento de datos

Todos los datos persistidos viven como JSON en `Data/`, creada automáticamente en el primer arranque.

**`Data/users.json`**

| Campo | Descripción |
|---|---|
| `Email` | Normalizado a minúsculas |
| `PasswordHash` | PBKDF2-SHA256, 100.000 iteraciones, sal aleatoria de 16 bytes. Formato `base64(sal):base64(hash)` |
| `IsVerified` | `true` una vez validado el código OTP |
| `RegisteredAt` / `VerifiedAt` | Fechas UTC |

Las contraseñas nunca se almacenan en texto plano; el formato de hash es compatible con una futura migración a ASP.NET Core Identity.

**`Data/faq.json`**

| Campo | Descripción |
|---|---|
| `Id` | GUID |
| `Question` / `Answer` | Contenido del ítem |
| `Category` | Agrupación (default "General") |
| `IsPublished` | `false` = borrador |
| `CreatedBy`, `CreatedAt`, `UpdatedAt` | Auditoría |

**Códigos OTP:** viven solo en memoria (`ConcurrentDictionary` en `AuthService`) y expiran automáticamente; se pierden si la app se reinicia.

**Datos en Qdrant:** los genera `CodeRAG.Indexer`, no `CodeRAG.Web`. Qdrant persiste su propio estado en su directorio de almacenamiento (`./storage` por defecto).

**`index_state_{colección}.json`:** generado por el indexer; almacena `{ Hash, File }` por chunk para detectar cambios y borrados de forma incremental.

### 3.4 Flujo de autenticación

```
REGISTRO
  [Register] email + password
       ├─ Valida que el email no exista
       ├─ Crea usuario con IsVerified=false
       ├─ Genera código OTP (6 dígitos, 10 min TTL, en memoria)
       ├─ Envía email con el código
       └─ Redirige a /Account/Verify

  [Verify] ingresa código
       ├─ Valida código (coincidencia + no expirado)
       ├─ Marca IsVerified=true en users.json
       ├─ Elimina código OTP de memoria
       ├─ Emite cookie de autenticación
       └─ Redirige a /Chat

LOGIN
  [Login] email + password
       ├─ Busca usuario en users.json
       ├─ Verifica contraseña (PBKDF2, tiempo constante)
       ├─ Si IsVerified=false → reenvía OTP → Verify
       ├─ Si IsVerified=true  → emite cookie
       └─ Redirige a /Chat (o ReturnUrl)
```

Cookie de sesión: 12 horas (no deslizante), `HttpOnly: true`, `SecurePolicy: SameAsRequest`.

### 3.5 Flujo RAG

```
1. Usuario ingresa pregunta y selecciona colección (si hay más de una)
2. ChatController detecta idioma activo y colección seleccionada
3. RagService.QueryAsync(pregunta, language, collection)
4. GetEmbeddingAsync(pregunta) → POST /api/embeddings (Ollama, bge-m3) → float[1024]
5. Qdrant.SearchAsync(colección, vector, limit=10) → top-10 fragmentos más similares
6. Construcción de contexto: "// Namespace.Clase.Metodo\n<código>\n" × 10
7. GenerateAnswerAsync(pregunta, contexto, language)
   Prompt de sistema según idioma → POST /api/generate (Ollama, qwen2.5, stream=false)
8. Retorna RagResponse { Answer, Sources[] }
9. La vista muestra Answer + Sources con scores
```

Payload almacenado por punto en Qdrant: `id`, `project`, `file`, `namespace`, `class`, `method`, `signature`, `return_type`, `code`, `interfaces`, `attributes`, `parameters`, `called_methods`.

### 3.6 Servicios

| Servicio | Vida | Responsabilidad |
|---|---|---|
| `AuthService` | Singleton, memoria | `GenerateCode(email)`, `ValidateCode(email, code)`. TTL desde `Auth:CodeExpireMinutes`. |
| `UserStore` | Singleton, JSON | `FindByEmail`, `CreateUser`, `VerifyPassword`, `MarkVerified`. Hashing PBKDF2-HMAC-SHA256, comparación con `CryptographicOperations.FixedTimeEquals`. |
| `FaqStore` | Singleton, JSON | `GetAll`, `GetPublished`, `GetById`, `Create`, `Update`, `Delete`. |
| `RagService` | Singleton | `QueryAsync(question, language="es", collection=null)`. Usa `HttpClient` (Ollama) + `QdrantClient` gRPC. Si `collection` es nulo, usa la colección por defecto de `appsettings.json`, permitiendo servir múltiples colecciones desde una sola instancia. |
| `EmailService` | Singleton | Envío de OTP vía MailKit/MimeKit, con o sin auth/TLS. |

### 3.7 Soporte bilingüe (español / inglés)

Resolución de idioma, en orden:

1. Cookie `.AspNetCore.Culture` (`c=es|uic=es`).
2. Cabecera `Accept-Language` del navegador (respaldo).
3. Español por defecto.

El cambio se hace vía `POST` a `CultureController.SetLanguage(culture, returnUrl)`, que escribe la cookie (1 año) y redirige.

Recursos: `Resources/SharedResource.resx` (español, fallback) y `SharedResource.en.resx` (inglés). Vistas usan `@inject IStringLocalizer<SharedResource> Loc` + `@Loc["Clave"]`. `AccountController` y `FaqController` inyectan el mismo localizador para los mensajes flash.

El prompt del LLM también varía por idioma (`ChatController` pasa `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName` a `RagService.QueryAsync`), garantizando que la respuesta llegue en el idioma de la interfaz sin importar el idioma de la pregunta.

**Agregar un tercer idioma:**

1. Crear `Resources/SharedResource.xx.resx` con las mismas claves.
2. Añadir `new CultureInfo("xx")` a `supportedCultures` en `Program.cs`.
3. Agregar el botón correspondiente en `Views/Shared/_Layout.cshtml`.
4. Añadir el bloque de prompt en `RagService.GenerateAnswerAsync`.

### 3.8 Configuración — `appsettings.json`

```json
{
  "CodeRAG": {
    "Ollama": {
      "BaseUrl":        "http://localhost:11434",
      "EmbeddingModel": "bge-m3",
      "LlmModel":       "qwen2.5",
      "VectorSize":     1024,
      "NumPredict":     2048,
      "NumCtx":         8192,
      "TimeoutSeconds": 300
    },
    "Qdrant": {
      "Host":       "localhost",
      "Port":       6334,
      "Collection": "code_chunks_bge-m3",
      "Collections": [
        { "Name": "code_chunks_bge-m3", "Alias": "Codebase Principal" }
      ]
    },
    "Smtp": {
      "Host":     "localhost",
      "Port":     25,
      "User":     "",
      "Password": "",
      "From":     "coderag@company.com",
      "UseSsl":   false
    },
    "Auth": {
      "CookieExpireHours": 12,
      "CodeExpireMinutes": 10
    }
  }
}
```

| Sección | Clave | Descripción |
|---|---|---|
| Ollama | `BaseUrl` | URL base del servidor Ollama |
| Ollama | `EmbeddingModel` | Debe coincidir con el modelo usado durante la ingesta |
| Ollama | `LlmModel` | Modelo para respuestas de chat |
| Ollama | `VectorSize` | Dimensiones del embedding (`bge-m3` → 1024) |
| Ollama | `NumPredict` | Máximo de tokens de respuesta (recomendado 2048) |
| Ollama | `NumCtx` | Ventana de contexto; con 10 fragmentos usar mínimo 8192 |
| Ollama | `TimeoutSeconds` | Timeout HTTP de `/api/generate` (default 300s) |
| Qdrant | `Host` / `Port` | Conexión gRPC (default puerto 6334) |
| Qdrant | `Collection` | Colección por defecto |
| Qdrant | `Collections[].Name` / `.Alias` | Nombre real y etiqueta mostrada en el selector de la UI |
| Smtp | `Host` / `Port` / `User` / `Password` / `From` / `UseSsl` | Configuración del servidor de correo |
| Auth | `CookieExpireHours` / `CodeExpireMinutes` | Duración de sesión y de código OTP |

> Para producción, mover `Smtp:Password` y credenciales a variables de entorno o a `appsettings.Production.json` (no versionado).

---

## 4. Dependencias externas

### Ollama

```bash
ollama serve
ollama pull bge-m3       # embeddings, 1024 dims
ollama pull qwen2.5      # chat
```

Puerto por defecto `11434`, configurable en `Ollama:BaseUrl`.

### Qdrant

```bash
docker run -d -p 6333:6333 -p 6334:6334 \
  -v $(pwd)/qdrant_storage:/qdrant/storage \
  qdrant/qdrant
```

Puerto REST `6333` (dashboard en `http://localhost:6333/dashboard`), puerto gRPC `6334` (usado por la aplicación). La colección se crea automáticamente al correr `CodeRAG.Indexer`.

### SMTP

| Entorno | Opción |
|---|---|
| Desarrollo local | [MailHog](https://github.com/mailhog/MailHog) (`localhost:1025`) o [Papercut SMTP](https://github.com/ChangemakerStudios/Papercut-SMTP) |
| Desarrollo / pruebas reales | Brevo (plan gratuito, 300 emails/día) |
| Producción interna | Relay SMTP corporativo |
| Producción cloud | SendGrid, Amazon SES, etc. |

```bash
docker run -d -p 1025:1025 -p 8025:8025 mailhog/mailhog
# Emails capturados en http://localhost:8025
```

**Brevo como relay SMTP** (recomendado para pruebas con buzones reales):

1. Crear cuenta gratuita en [app.brevo.com](https://app.brevo.com/).
2. **Settings → SMTP & API → SMTP** para obtener las credenciales.

| Campo | Valor |
|---|---|
| Host | `smtp-relay.brevo.com` |
| Port | `587` (STARTTLS) |
| User | Email de la cuenta Brevo |
| Password | **SMTP Key** generada en el panel (no la contraseña de la cuenta) |
| UseSsl | `false` |

> No subir `appsettings.json` con credenciales reales al repositorio. Usar `appsettings.Development.json` (excluido de git) o variables de entorno, ej. `set CodeRAG__Smtp__Password=xsmtpsib-XXXX...`.

---

## 5. Dependencias NuGet

**CodeRAG.Indexer** (net9.0, x64):

| Paquete | Versión | Uso |
|---|---|---|
| `Microsoft.CodeAnalysis.CSharp` | 4.12.0 | Parser sintáctico |
| `Microsoft.Extensions.Configuration` | 9.0.0 | Lectura de config |
| `Microsoft.Extensions.Configuration.Binder` | 9.0.0 | `Get<T>()` |
| `Microsoft.Extensions.Configuration.Json` | 9.0.0 | `appsettings.json` |
| `Qdrant.Client` | 1.18.1 | Cliente gRPC Qdrant |

**CodeRAG.Web** (net9.0):

| Paquete | Versión | Uso |
|---|---|---|
| `MailKit` | 4.17.0 | Envío de emails SMTP |
| `Microsoft.Extensions.Localization` | 10.0.9 | Soporte bilingüe |
| `Qdrant.Client` | 1.18.1 | Cliente gRPC Qdrant |

---

## 6. CodeRAG.Indexer — Ejecución de la ingesta

### 6.1 Corrida completa

```
CodeRAG.Indexer.exe
CodeRAG.Indexer.exe C:\Source\MiApp
```

Procesa todo el árbol desde `RootPath`. Los chunks que ya no existen en el código fuente se borran automáticamente de Qdrant y del state store.

### 6.2 Corrida parcial por directorio (`--include`)

```
CodeRAG.Indexer.exe --include C:\Source\MiApp\Modules\Dispatch
CodeRAG.Indexer.exe --include C:\Source\MiApp\Modules\Dispatch --include C:\Source\MiApp\Modules\Units
```

Solo procesa y purga chunks dentro de los directorios indicados; los demás módulos permanecen intactos. Las rutas deben ser absolutas.

### 6.3 Selección de colección (`--collection`)

Prioridad: `--collection` CLI > `Indexer:Qdrant:Collection` en config > derivado del modelo (`code_chunks_{modelo}`).

```
CodeRAG.Indexer.exe --collection code_chunks_tasks
CodeRAG.Indexer.exe --include C:\Source\App\Modules\Tasks --collection code_chunks_tasks
```

Cada colección tiene su propio `index_state_{colección}.json` — sin interferencia entre corridas de distintas colecciones.

### 6.4 State store

```json
{
  "a1b2c3d4-e5f6-7890-abcd-ef1234567890": {
    "Hash": "3FA85F64A2B7E38B...",
    "File": "C:\\Source\\MiApp\\Modules\\Dispatch\\DispatchEngine.cs"
  }
}
```

`Hash` determina si el chunk necesita re-embed; `File` permite scopear la purga en corridas parciales. La migración desde el formato anterior (solo hash) es automática; no borra datos de Qdrant.

### 6.5 Detección y purga de chunks eliminados

| Modo | Candidatos a purga |
|---|---|
| Completo | Todos los IDs del state store que no aparecen en la corrida actual |
| Parcial (`--include`) | Solo IDs cuyo `File` cae en los directorios incluidos y no aparecen en la corrida actual |

### 6.6 Buenas prácticas

- **Corrida completa:** primera indexación, tras refactors grandes, al cambiar de modelo de embedding, o para mantenimiento periódico.
- **`--include`:** cambios acotados a un módulo, codebases muy grandes, desarrollo activo en un área puntual.
- **`--collection`:** soluciones de propósito específico que conviene mantener separadas, o para probar un modelo nuevo en paralelo sin afectar producción.

**Flujo recomendado para una colección dedicada:**

1. `CodeRAG.Indexer.exe C:\Source\App\Tasks --collection code_chunks_tasks`
2. Agregar en `appsettings.json` del web: `{ "Name": "code_chunks_tasks", "Alias": "Tareas Específicas" }`
3. El selector de colección aparece automáticamente en la UI del chat.

---

## 7. Solución de problemas comunes

**El chat devuelve error de conexión a Ollama** — verificar `ollama list`; confirmar que `BaseUrl` coincide; si la app corre en otro host, configurar `OLLAMA_HOST=0.0.0.0` en el servidor Ollama.

**La búsqueda no devuelve resultados** — la colección debe existir y tener puntos (ver `http://localhost:6333/dashboard`); el modelo de embedding en `Ollama:EmbeddingModel` debe coincidir con el usado al indexar.

**El email de verificación no llega** — usar MailHog en desarrollo; revisar configuración SMTP y logs de `EmailService`; si el OTP expiró y la cuenta quedó bloqueada, el usuario puede reintentar el registro solo si se borra su entrada de `Data/users.json`.

**La respuesta del chat se corta a mitad de oración** — se alcanzó el límite de `NumPredict` o `NumCtx`. Aumentar `NumPredict` (≥2048) o `NumCtx` (12288–16384 según VRAM); en modelos pequeños, reducir el `limit` de resultados de Qdrant en `RagService.QueryAsync`. Verificar también `TimeoutSeconds`.

**La aplicación no arranca tras un reinicio** — verificar que `Data/users.json` y `Data/faq.json` tengan JSON válido; en caso de corrupción, renombrar o eliminar el archivo (se regenera vacío).

**Los códigos OTP se pierden al reiniciar** — comportamiento esperado, viven solo en memoria.

**Una corrida del indexer sobre un directorio borra datos de otros módulos** — problema del formato de state store anterior a `File`. Resuelto en la versión actual usando `--include`; si el state sigue en formato antiguo, hacer primero una corrida completa sin `--include` para migrarlo.

**El indexer re-indexa todo aunque no hubo cambios** — el archivo de state no fue encontrado (renombrado de `index_state_{modelo}.json` a `index_state_{colección}.json`, colección nueva por primera vez, o state eliminado manualmente). Es seguro: es un upsert.

**El indexer no encuentra archivos con `--include`** — la ruta debe ser absoluta y subdirectorio del `RootPath`; `bin`, `obj`, `.vs`, `.git`, `packages`, `node_modules`, `TestResults` siempre se excluyen.

---

## 8. Guía de extensión: FAQ completo

El módulo FAQ actual (JSON en disco) está pensado para crecer. Cambios recomendados:

**8.1 Migrar a base de datos (EF Core)** — reemplazar `FaqStore` por un `DbContext` (`Microsoft.EntityFrameworkCore.Sqlite`), con `DbSet<FaqItem>` y `DbSet<ApplicationUser>`, registrado en `Program.cs` vía `AddDbContext`.

**8.2 Categorías como entidad propia** — clase `FaqCategory` con `Id`, `Name`, `Description`, `SortOrder`.

**8.3 Render de Markdown** — agregar [Markdig](https://github.com/xoofx/markdig) para renderizar `Answer` como HTML (`@Html.Raw(Markdig.Markdown.ToHtml(item.Answer))`).

**8.4 Búsqueda full-text** — endpoint `Search(string q)` en `FaqController` filtrando por `Question`/`Answer`.

**8.5 Generación asistida por IA** — botón "Generate answer with AI" que invoque `RagService.QueryAsync(question)` y prellene el campo `Answer`.

**8.6 Campos adicionales para `FaqItem`** — `ViewCount`, `UpvoteCount`, `Tags`, `RelatedUrls`.

---

*Documentación técnica generada para CodeRAG — .NET 9 / ASP.NET Core MVC + CodeRAG.Indexer.*
