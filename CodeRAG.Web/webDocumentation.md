# CodeRAG Web — Documentación

> Aplicación web MVC (.NET 9) para consultar el codebase legacy mediante lenguaje natural,
> usando modelos locales de Ollama y búsqueda semántica sobre Qdrant.
> Todo el procesamiento es privado: ningún dato sale de la red local.

---

## Tabla de contenido

1. [Guía de usuario](#1-guía-de-usuario)
   - 1.1 [Registro de cuenta](#11-registro-de-cuenta)
   - 1.2 [Verificación de email](#12-verificación-de-email-otp)
   - 1.3 [Inicio de sesión](#13-inicio-de-sesión)
   - 1.4 [Chat con el codebase](#14-chat-con-el-codebase)
   - 1.5 [Módulo FAQ](#15-módulo-faq)
   - 1.6 [Selector de idioma](#16-selector-de-idioma)
   - 1.7 [Cierre de sesión](#17-cierre-de-sesión)
   - 1.8 [Selector de colección](#18-selector-de-colección)
2. [Información técnica](#2-información-técnica)
   - 2.1 [Arquitectura general](#21-arquitectura-general)
   - 2.2 [Estructura de carpetas](#22-estructura-de-carpetas)
   - 2.3 [Almacenamiento de datos](#23-almacenamiento-de-datos)
   - 2.4 [Flujo de autenticación](#24-flujo-de-autenticación)
   - 2.5 [Flujo RAG (Retrieval-Augmented Generation)](#25-flujo-rag)
   - 2.6 [Servicios](#26-servicios)
   - 2.7 [Soporte bilingüe (español / inglés)](#27-soporte-bilingüe-español--inglés)
   - 2.8 [Configuración — appsettings.json](#28-configuración--appsettingsjson)
3. [Dependencias externas](#3-dependencias-externas)
4. [Guía de extensión: FAQ completo](#4-guía-de-extensión-faq-completo)
5. [Solución de problemas comunes](#5-solución-de-problemas-comunes)
6. [CodeRAG.Indexer — Ejecución de la ingesta](#6-coderagindexer--ejecución-de-la-ingesta)
   - 6.1 [Corrida completa](#61-corrida-completa)
   - 6.2 [Corrida parcial por directorio (--include)](#62-corrida-parcial-por-directorio---include)
   - 6.3 [Selección de colección (--collection)](#63-selección-de-colección---collection)
   - 6.4 [State store](#64-state-store)
   - 6.5 [Detección y purga de chunks eliminados](#65-detección-y-purga-de-chunks-eliminados)
   - 6.6 [Buenas prácticas](#66-buenas-prácticas)

---

## 1. Guía de usuario

### 1.1 Registro de cuenta

Navegar a `/Account/Register`.

1. Ingresar el **email corporativo** y una **contraseña** (mínimo 8 caracteres).
2. Confirmar la contraseña en el segundo campo.
3. Presionar **"Send verification code"**.

La aplicación crea la cuenta en estado *no verificado* y envía un código numérico de 6 dígitos al email indicado. Se redirige automáticamente a la pantalla de verificación.

> Si el email ya está registrado, el sistema lo indica sin crear duplicados.

---

### 1.2 Verificación de email (OTP)

Pantalla: `/Account/Verify`

1. Revisar el correo electrónico (incluyendo la carpeta de spam).
2. Ingresar los **6 dígitos** recibidos en el campo de código.
3. Presionar **"Verify"**.

El código tiene una vigencia de **10 minutos** (configurable). Si el código expiró o no llegó, usar el enlace **"Resend code"** para generar uno nuevo.

Una vez verificado, la sesión se inicia automáticamente y se redirige al Chat.

> El código es de un solo uso: al verificarse correctamente queda invalidado.

---

### 1.3 Inicio de sesión

Pantalla: `/Account/Login`

1. Ingresar email y contraseña.
2. Presionar **"Sign in"**.

Si la cuenta existe y la contraseña es correcta, la sesión queda activa por **12 horas** (configurable). Si la cuenta no fue verificada aún, el sistema envía un nuevo código y redirige a la verificación.

---

### 1.4 Chat con el codebase

Pantalla: `/Chat` (requiere sesión activa)

El chat permite hacer preguntas en lenguaje natural sobre el código fuente indexado.

**Cómo usarlo:**

1. Escribir la pregunta en el área de texto. Ejemplos:
   - *¿Cómo funciona el despacho de unidades?*
   - *¿Qué hace el método `AddUnit` en `UnitsViewModel`?*
   - *¿Qué clases implementan `IAuthService`?*
   - *¿Cómo se registra un evento de auditoría?*
2. Presionar **"Ask"**. El botón muestra un spinner mientras se procesa.
3. La respuesta aparece en la tarjeta **Answer** con el texto generado por el modelo.
4. Debajo de la respuesta se despliegan los **Code sources**: los fragmentos de código recuperados de Qdrant que sirvieron de contexto para generar la respuesta.

**Selector de colección:**

Si hay más de una colección Qdrant configurada, aparece un grupo de botones encima del área de texto. Cada botón muestra el **alias** asignado en la configuración (no el nombre técnico de la colección). El botón activo se resalta en violeta.

- Hacer clic en un botón para seleccionar la colección a consultar.
- La selección se refleja también en la barra lateral derecha.
- Si solo hay una colección configurada, el selector no se muestra.

**Panel de fuentes:**
- Cada fuente muestra la clase y método, el archivo de origen, y el porcentaje de similitud semántica.
- La barra lateral derecha muestra las 5 fuentes con mayor relevancia como barras de progreso.

> El chat no tiene memoria entre preguntas (una pregunta por página). Cada consulta es independiente.

---

### 1.5 Módulo FAQ

Pantalla: `/Faq`

El módulo FAQ permite documentar respuestas a preguntas frecuentes sobre el sistema.

#### Vista pública (usuarios no autenticados)

- Muestra únicamente los ítems marcados como **publicados**.
- Los ítems se agrupan por **categoría** en acordeón desplegable.

#### Vista autenticada

Además de los ítems publicados, los usuarios con sesión ven:
- Los ítems en estado **borrador** (marcados con etiqueta amarilla "Draft").
- Botones **Edit** y **Delete** por ítem.
- Botón **"+ New item"** en la esquina superior derecha.

#### Crear un ítem FAQ

1. Presionar **"+ New item"**.
2. Completar:
   - **Question**: la pregunta (mínimo 10 caracteres).
   - **Answer**: la respuesta detallada. Admite texto plano con saltos de línea.
   - **Category**: categoría para agrupar (por defecto: "General").
   - **Publish immediately**: marcar para publicarlo de inmediato; sin marcar queda como borrador.
3. Presionar **"Save"**.

#### Editar o eliminar

- **Edit**: abre el formulario con los datos actuales. Al guardar se actualiza la fecha de modificación.
- **Delete**: pide confirmación antes de eliminar permanentemente.

---

### 1.6 Selector de idioma

La barra de navegación superior muestra dos botones: **ES** y **EN**. El botón activo aparece resaltado en violeta.

- Presionar **ES** para cambiar la interfaz al español (idioma por defecto).
- Presionar **EN** para cambiar la interfaz al inglés.

La selección se guarda en una cookie de navegador con vigencia de **1 año**, por lo que persiste entre sesiones. No se requiere recargar la página manualmente; el cambio es inmediato al hacer clic.

**Efecto en el chat:** el modelo de lenguaje recibe instrucción explícita de responder en el idioma seleccionado. Una pregunta hecha en inglés con el modo EN activo recibirá una respuesta en inglés; la misma pregunta con ES activo recibirá respuesta en español, independientemente del idioma en que esté escrita la pregunta.

---

### 1.7 Cierre de sesión

Usar el botón **"Cerrar sesión"** / **"Sign out"** en la barra de navegación superior. La sesión expira también automáticamente a las 12 horas (configurable).

---

### 1.8 Selector de colección

Disponible en la pantalla de Chat cuando hay **más de una colección** configurada en `appsettings.json`.

El selector aparece como un grupo de botones sobre el área de pregunta. Cada botón muestra el **alias** definido en la configuración — un nombre amigable en lugar del nombre técnico de la colección en Qdrant.

**Ejemplo:** el alias `"Codebase Principal"` puede corresponder internamente a la colección `code_chunks_bge-m3`.

La colección seleccionada se envía junto con la pregunta; el RAG busca únicamente en esa colección. La primera colección de la lista es la seleccionada por defecto al cargar la página.

Para agregar o renombrar colecciones en el menú, editar la sección `CodeRAG:Qdrant:Collections` en `appsettings.json` (ver [sección 2.8](#28-configuración--appsettingsjson)).

---

## 2. Información técnica

### 2.1 Arquitectura general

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
   ├── AuthService        → Generación y validación de códigos OTP (memoria)
   ├── EmailService       → Envío de emails mediante SMTP (MailKit)
   ├── RagService         → Embedding + búsqueda Qdrant + generación Ollama
   └── FaqStore           → Persistencia de ítems FAQ (JSON, disco)
   │
   ├── Ollama             → LLM y embedding local (HTTP, puerto 11434)
   └── Qdrant             → Base de datos vectorial (gRPC, puerto 6334)
```

**Stack:**
- Runtime: .NET 9 / ASP.NET Core MVC
- UI: Bootstrap 5.3 + Bootstrap Icons (CDN)
- Autenticación: Cookie authentication (sin ASP.NET Identity)
- Localización: ASP.NET Core Localization (`IStringLocalizer`, `.resx`, cookie de cultura)
- LLM / Embedding: Ollama (local, sin internet)
- Vector DB: Qdrant (local, sin internet)
- Email: MailKit / MimeKit (SMTP)
- Persistencia de usuarios y FAQ: archivos JSON locales

---

### 2.2 Estructura de carpetas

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
│   ├── ApplicationUser.cs       # Entidad de usuario (email, hash, estado verificado)
│   ├── FaqItem.cs               # Entidad FAQ
│   ├── AppModels.cs             # ChatMessage, CodeChunkResult, RagResponse
│   ├── SharedResource.cs        # Clase marcador para localización compartida
│   └── ViewModels/
│       ├── AccountViewModels.cs # RegisterVM, LoginVM, VerifyVM
│       ├── ChatViewModel.cs     # ChatVM
│       └── FaqViewModels.cs     # FaqCreateVM, FaqEditVM
│
├── Resources/
│   ├── SharedResource.resx      # Cadenas en español (idioma por defecto)
│   └── SharedResource.en.resx  # Cadenas en inglés
│
├── Services/
│   ├── AuthService.cs           # OTP: generación y validación en memoria
│   ├── EmailService.cs          # Envío de emails (MailKit)
│   ├── UserStore.cs             # Usuarios: CRUD + hashing + JSON persistence
│   ├── FaqStore.cs              # FAQ: CRUD + JSON persistence
│   └── RagService.cs            # Embedding → Qdrant → Ollama → respuesta
│
├── Configuration/
│   └── CodeRagConfig.cs         # Clases de configuración tipada
│
├── Views/
│   ├── _ViewImports.cshtml      # @inject IStringLocalizer<SharedResource> Loc
│   ├── Shared/_Layout.cshtml    # Layout oscuro con nav, botones ES/EN, alerts
│   ├── Account/                 # Register.cshtml, Login.cshtml, Verify.cshtml
│   ├── Chat/Index.cshtml        # Formulario + resultado + fuentes
│   ├── Faq/                     # Index.cshtml, Create.cshtml, Edit.cshtml
│   └── Home/Error.cshtml
│
├── Data/                        # Generado en ejecución — NO subir a git
│   ├── users.json               # Usuarios registrados (contraseñas hasheadas)
│   └── faq.json                 # Ítems FAQ
│
├── appsettings.json             # Configuración principal
├── appsettings.Development.json # Overrides de desarrollo
├── Program.cs                   # Bootstrap de la aplicación
└── webDocumentation.md          # Este archivo
```

---

### 2.3 Almacenamiento de datos

Todos los datos persistidos se guardan como archivos JSON dentro de la carpeta `Data/` en la raíz del proyecto web. Esta carpeta se crea automáticamente en el primer arranque.

#### `Data/users.json`

Almacena los usuarios registrados. Formato de ejemplo:

```json
[
  {
    "Email": "usuario@empresa.com",
    "PasswordHash": "base64salt:base64hash",
    "IsVerified": true,
    "RegisteredAt": "2025-06-15T10:30:00Z",
    "VerifiedAt": "2025-06-15T10:31:45Z"
  }
]
```

| Campo | Descripción |
|---|---|
| `Email` | Normalizado a minúsculas |
| `PasswordHash` | PBKDF2-SHA256, 100.000 iteraciones, sal aleatoria de 16 bytes. Formato `base64(sal):base64(hash)` |
| `IsVerified` | `true` una vez que el usuario validó el código OTP |
| `RegisteredAt` | Fecha/hora UTC de registro |
| `VerifiedAt` | Fecha/hora UTC de primera verificación (`null` hasta verificar) |

> **Seguridad:** Las contraseñas nunca se almacenan en texto plano. El formato de hash es compatible con migración futura a ASP.NET Core Identity.

#### `Data/faq.json`

Almacena los ítems FAQ. Formato de ejemplo:

```json
[
  {
    "Id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "Question": "¿Cómo funciona el despacho de unidades?",
    "Answer": "El despacho se inicia desde UnitsViewModel.DispatchEvent...",
    "Category": "Dispatching",
    "IsPublished": true,
    "CreatedBy": "admin@empresa.com",
    "CreatedAt": "2025-06-15T11:00:00Z",
    "UpdatedAt": "2025-06-15T11:05:00Z"
  }
]
```

| Campo | Descripción |
|---|---|
| `Id` | GUID generado automáticamente al crear |
| `Question` | Texto de la pregunta |
| `Answer` | Texto de la respuesta (puede incluir saltos de línea) |
| `Category` | Agrupación en la vista; por defecto "General" |
| `IsPublished` | `false` = borrador (solo visible para autenticados) |
| `CreatedBy` | Email del usuario que creó el ítem |
| `CreatedAt` / `UpdatedAt` | Fechas UTC de creación y última modificación |

#### Códigos OTP pendientes

Los códigos de verificación **no se persisten en disco**. Se almacenan en memoria (`ConcurrentDictionary` en `AuthService`) y expiran automáticamente. Si la aplicación se reinicia, los códigos pendientes se pierden; el usuario debe solicitar uno nuevo.

#### Datos en Qdrant

Los embeddings del código fuente no los gestiona esta aplicación — los genera el proyecto `CodeRAG.Indexer`. El servidor Qdrant guarda su estado en su propio directorio de almacenamiento (configurable en Qdrant, por defecto `./storage`).

#### `index_state_{colección}.json` (CodeRAG.Indexer)

Archivo generado por el indexer en su directorio de trabajo. Almacena el hash y la ruta de cada chunk para detectar cambios y borrados de forma incremental. Se genera uno por colección Qdrant (ej. `index_state_code_chunks_bge-m3.json`, `index_state_code_chunks_tasks.json`).

```json
{
  "a1b2c3d4-...-ef56": { "Hash": "3FA85F64...", "File": "C:\\Source\\App\\Units\\UnitService.cs" },
  "7890abcd-...-1234": { "Hash": "2C26B469...", "File": "C:\\Source\\App\\Dispatch\\DispatchEngine.cs" }
}
```

El campo `File` (agregado en la versión actual) permite scopear la purga de chunks a directorios específicos en corridas parciales. En el formato anterior solo se almacenaba el hash; la migración es automática al primer arranque del indexer (los `File` quedan vacíos y se rellenan en la siguiente corrida de cada archivo).

---

### 2.4 Flujo de autenticación

```
REGISTRO
  [Register] email + password
       │
       ├─ Valida que email no exista
       ├─ Crea usuario con IsVerified=false
       ├─ Genera código OTP (6 dígitos, 10 min TTL, en memoria)
       ├─ Envía email con el código
       └─ Redirige a /Account/Verify

  [Verify] ingresa código
       │
       ├─ Valida código (coincidencia + no expirado)
       ├─ Marca IsVerified=true en users.json
       ├─ Elimina código OTP de memoria
       ├─ Emite cookie de autenticación
       └─ Redirige a /Chat

LOGIN
  [Login] email + password
       │
       ├─ Busca usuario en users.json
       ├─ Verifica contraseña (PBKDF2, tiempo constante)
       ├─ Si IsVerified=false → reenvía OTP → Verify
       ├─ Si IsVerified=true  → emite cookie
       └─ Redirige a /Chat (o ReturnUrl)
```

**Cookie de sesión:**
- Duración: 12 horas (no deslizante).
- `HttpOnly: true` — no accesible desde JavaScript.
- `SecurePolicy: SameAsRequest` — HTTPS en producción, HTTP en desarrollo.

---

### 2.5 Flujo RAG

Cada consulta en `/Chat` sigue estos pasos:

```
1. Usuario ingresa pregunta y selecciona colección (si hay más de una)
       │
2. ChatController detecta idioma activo y colección seleccionada
   CultureInfo.CurrentUICulture.TwoLetterISOLanguageName → "es" | "en"
   model.SelectedCollection → nombre de colección Qdrant (o null → colección por defecto)
       │
3. RagService.QueryAsync(pregunta, language, collection)
   Resuelve colección efectiva:
     collection no nulo/vacío → usa esa colección
     collection nulo          → usa la colección por defecto de config
       │
4. GetEmbeddingAsync(pregunta)
   POST http://localhost:11434/api/embeddings
   { "model": "bge-m3", "prompt": "..." }
   → float[] de 1024 dimensiones
       │
5. Qdrant.SearchAsync(targetCollection, vector, limit=10)
   → top-10 fragmentos de código más similares semánticamente
       │
6. Construir contexto:
   "// Namespace.Clase.Metodo\n<código fuente>\n"
   (concatenación de los 10 fragmentos)
       │
7. GenerateAnswerAsync(pregunta, contexto, language)
   El prompt del sistema varía según el idioma:
     ES → "Eres un ingeniero de software senior... Responde en español."
     EN → "You are a senior software engineer... Respond in English."
   POST http://localhost:11434/api/generate
   { "model": "qwen2.5", "prompt": "...[contexto]...[pregunta]...", "stream": false }
   → string con la respuesta del LLM en el idioma seleccionado
       │
8. Retorna RagResponse { Answer, Sources[] }
       │
9. La vista muestra Answer + Sources con scores
```

**Colección Qdrant:** resuelta en cada request. El `ChatController` inyecta `QdrantOptions` y expone `EffectiveCollections` (lista de `CollectionEntry { Name, Alias }`) al `ViewBag`. La vista muestra el selector de colección solo cuando hay más de una entrada.

Cada punto en la colección tiene el payload:

| Campo payload | Contenido |
|---|---|
| `id` | UUID derivado del SHA-256(archivo\|clase\|firma) |
| `project` | Nombre del proyecto C# |
| `file` | Ruta relativa del archivo fuente |
| `namespace` | Namespace de la clase |
| `class` | Nombre de la clase |
| `method` | Nombre del método |
| `signature` | Firma completa del método |
| `return_type` | Tipo de retorno |
| `code` | Código fuente del método/fragmento |
| `interfaces` | Interfaces implementadas |
| `attributes` | Atributos del método |
| `parameters` | Parámetros del método |
| `called_methods` | Métodos que invoca |

---

### 2.6 Servicios

#### `AuthService` (singleton, en memoria)

Gestiona los códigos OTP. Los códigos se almacenan en un `ConcurrentDictionary<email, PendingVerification>`.

```
GenerateCode(email) → string (6 dígitos)
ValidateCode(email, code) → bool (y elimina el código si válido)
```

El TTL del código se toma de `Auth:CodeExpireMinutes` en `appsettings.json`.

#### `UserStore` (singleton, JSON)

Gestiona la persistencia de usuarios. Carga `Data/users.json` al iniciarse y escribe en disco en cada cambio.

```
FindByEmail(email)            → ApplicationUser?
CreateUser(email, password)   → bool (false si email ya existe)
VerifyPassword(email, pass)   → bool
MarkVerified(email)           → void
```

**Hashing:** PBKDF2 con HMAC-SHA256, 100.000 iteraciones, sal de 16 bytes. Usa `CryptographicOperations.FixedTimeEquals` para la comparación (protege contra timing attacks).

#### `FaqStore` (singleton, JSON)

Gestiona la persistencia de ítems FAQ. Carga `Data/faq.json` al iniciarse.

```
GetAll()           → IReadOnlyList<FaqItem>  (todos, por fecha desc)
GetPublished()     → IReadOnlyList<FaqItem>  (publicados, por categoría)
GetById(id)        → FaqItem?
Create(item)       → FaqItem  (asigna Id y timestamps)
Update(item)       → bool
Delete(id)         → bool
```

#### `RagService` (singleton)

Coordina la consulta RAG. Usa `HttpClient` para llamar a la API REST de Ollama y `QdrantClient` (gRPC) para buscar en la colección vectorial.

```
QueryAsync(question, language = "es", collection = null) → RagResponse
```

- `language` (`"es"` o `"en"`) — controla el idioma del prompt del sistema enviado a Ollama.
- `collection` — nombre de la colección Qdrant a consultar. Si es `null` o vacío, se usa la colección por defecto definida en `appsettings.json` (`CodeRAG:Qdrant:Collection`). Esto permite que una instancia singleton de `RagService` sirva múltiples colecciones por request.

#### `EmailService` (singleton)

Envía los emails de verificación usando MailKit/MimeKit. Soporta SMTP con o sin autenticación, y con o sin TLS/SSL.

---

### 2.7 Soporte bilingüe (español / inglés)

La aplicación soporta dos idiomas: **español** (por defecto) e **inglés**. El idioma activo afecta a toda la interfaz y al comportamiento del modelo de lenguaje.

#### Mecanismo de selección de idioma

1. **Cookie de cultura** — `CookieRequestCultureProvider` lee la cookie `.AspNetCore.Culture`. Su valor sigue el estándar `c=es|uic=es`.
2. **Cabecera del navegador** — si la cookie no existe, se usa `AcceptLanguageHeaderRequestCultureProvider` como respaldo.
3. **Idioma por defecto** — si ningún proveedor resuelve el idioma, se usa **español** (`"es"`).

El cambio de idioma se hace mediante una petición `POST` a `CultureController.SetLanguage(culture, returnUrl)`, que escribe la cookie con vigencia de 1 año y redirige de vuelta a la página actual.

#### Archivos de recursos

| Archivo | Idioma | Uso |
|---|---|---|
| `Resources/SharedResource.resx` | Español | Cadenas por defecto (fallback) |
| `Resources/SharedResource.en.resx` | Inglés | Cadenas en inglés |

Todas las vistas inyectan el localizador mediante `@inject IStringLocalizer<SharedResource> Loc` (declarado en `_ViewImports.cshtml`) y usan `@Loc["Clave"]` para obtener la cadena en el idioma activo.

#### Mensajes de controladores

`AccountController` y `FaqController` inyectan `IStringLocalizer<SharedResource>` para que los mensajes flash (`TempData["Success"]`, `TempData["Info"]`) también se muestren en el idioma activo.

#### Prompt del LLM

`ChatController` pasa `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName` a `RagService.QueryAsync`. El servicio construye un prompt del sistema diferente según el idioma:

```
ES: "Eres un ingeniero de software senior... Responde en español."
EN: "You are a senior software engineer... Respond in English."
```

Esto garantiza que el modelo responda en el idioma de la interfaz, independientemente del idioma en que esté escrita la pregunta.

#### Agregar un tercer idioma

1. Crear `Resources/SharedResource.xx.resx` con las mismas claves.
2. Añadir `new CultureInfo("xx")` al array `supportedCultures` en `Program.cs`.
3. Agregar el botón correspondiente en `Views/Shared/_Layout.cshtml`.
4. Añadir el bloque de prompt en `RagService.GenerateAnswerAsync`.

---

### 2.8 Configuración — `appsettings.json`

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
        { "Name": "code_chunks_bge-m3", "Alias": "Codebase Principal" },
        { "Name": "code_chunks_tasks",   "Alias": "Tareas Específicas" }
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
| Ollama | `EmbeddingModel` | Modelo para generar embeddings. Debe coincidir con el usado durante la ingesta |
| Ollama | `LlmModel` | Modelo para generar respuestas de chat |
| Ollama | `VectorSize` | Dimensiones del embedding. `bge-m3` → 1024 |
| Ollama | `NumPredict` | Máximo de tokens a generar en la respuesta. Default `-1` en Ollama puede ser muy bajo; recomendado `2048` |
| Ollama | `NumCtx` | Tamaño de la ventana de contexto (prompt + respuesta). Con 10 fragmentos de código, usar mínimo `8192` |
| Ollama | `TimeoutSeconds` | Timeout HTTP para `/api/generate`. Modelos locales pueden tardar; default `300` s |
| Qdrant | `Host` / `Port` | Conexión gRPC a Qdrant (por defecto puerto 6334) |
| Qdrant | `Collection` | Colección por defecto. Se usa cuando `Collections` está vacío o cuando `RagService` recibe `collection = null` |
| Qdrant | `Collections[].Name` | Nombre real de la colección en Qdrant |
| Qdrant | `Collections[].Alias` | Etiqueta mostrada en el selector de colección de la UI. Si la lista está vacía, se usa `Collection` como única opción sin selector visible |
| Smtp | `Host` / `Port` | Servidor SMTP para enviar emails |
| Smtp | `User` / `Password` | Credenciales SMTP (dejar vacío si el servidor no requiere auth) |
| Smtp | `From` | Dirección remitente de los emails de verificación |
| Smtp | `UseSsl` | `true` para SSL/TLS (puerto 465), `false` para STARTTLS o sin cifrado |
| Auth | `CookieExpireHours` | Duración de la sesión autenticada |
| Auth | `CodeExpireMinutes` | Tiempo de vida del código OTP |

> Para producción, mover `Smtp:Password` y cualquier credencial a variables de entorno o a `appsettings.Production.json` (no incluir en git).

---

## 3. Dependencias externas

### Ollama

Servidor LLM local. Debe estar corriendo antes de iniciar la aplicación.

```bash
# Instalar y correr Ollama
ollama serve

# Modelos requeridos (descargar una vez)
ollama pull bge-m3       # modelo de embedding (1024 dims)
ollama pull qwen2.5      # modelo de chat
```

Puerto por defecto: `11434`. Configurable en `Ollama:BaseUrl`.

### Qdrant

Base de datos vectorial. Debe estar corriendo y tener la colección creada por el indexer.

```bash
# Con Docker
docker run -d -p 6333:6333 -p 6334:6334 \
  -v $(pwd)/qdrant_storage:/qdrant/storage \
  qdrant/qdrant

# Puerto REST: 6333 (dashboard en http://localhost:6333/dashboard)
# Puerto gRPC: 6334 (usado por la aplicación)
```

La colección `code_chunks_bge-m3` se crea automáticamente al ejecutar `CodeRAG.Indexer`.

### SMTP

Servidor de correo para enviar los códigos OTP. Opciones según entorno:

| Entorno | Opción |
|---|---|
| Desarrollo local | [MailHog](https://github.com/mailhog/MailHog) (`localhost:1025`, sin auth) o [Papercut SMTP](https://github.com/ChangemakerStudios/Papercut-SMTP) |
| Desarrollo / pruebas reales | **Brevo** (plan gratuito, 300 emails/día, emails reales) |
| Producción interna | Relay SMTP corporativo |
| Producción cloud | SendGrid, Amazon SES, etc. |

```bash
# MailHog con Docker (captura emails sin enviarlos, solo desarrollo)
docker run -d -p 1025:1025 -p 8025:8025 mailhog/mailhog
# Ver emails capturados en http://localhost:8025
```

#### Brevo como SMTP relay (recomendado para pruebas con emails reales)

[Brevo](https://app.brevo.com/) (ex Sendinblue) ofrece un plan gratuito con **300 emails/día** sin tarjeta de crédito, ideal para probar el flujo de verificación con buzones reales.

**Pasos para configurarlo:**

1. Crear cuenta gratuita en [app.brevo.com](https://app.brevo.com/)
2. Ir a **Settings → SMTP & API → SMTP**
3. Copiar las credenciales:

| Campo | Valor |
|---|---|
| Host | `smtp-relay.brevo.com` |
| Port | `587` (STARTTLS) |
| User | Tu email de cuenta Brevo |
| Password | **SMTP Key** generada en el panel (no la contraseña de la cuenta) |
| UseSsl | `false` (STARTTLS en puerto 587) |

4. Actualizar `appsettings.json`:

```json
"Smtp": {
  "Host":     "smtp-relay.brevo.com",
  "Port":     587,
  "User":     "tu-email@ejemplo.com",
  "Password": "xsmtpsib-XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX",
  "From":     "coderag@tu-dominio.com",
  "UseSsl":   false
}
```

> **Importante:** el campo `Password` debe ser la **SMTP Key** de Brevo (comienza con `xsmtpsib-`), no la contraseña de acceso al panel. Se genera en *Settings → SMTP & API*.

> **Seguridad:** No subir `appsettings.json` con credenciales reales al repositorio. Usar `appsettings.Development.json` (excluido de git) o variables de entorno:
> ```bash
> set CodeRAG__Smtp__Password=xsmtpsib-XXXX...
> ```

**Verificar el envío desde el panel Brevo:**
- *Transactional → Email* muestra el historial de todos los mensajes enviados, incluyendo estado de entrega y aperturas.

---

## 4. Guía de extensión: FAQ completo

La arquitectura actual del módulo FAQ está diseñada para crecer. Los siguientes son los cambios recomendados para construir un FAQ completo:

### 4.1 Migrar a base de datos (EF Core)

Reemplazar `FaqStore` (JSON) por un `DbContext` de Entity Framework Core:

```csharp
// 1. Agregar paquetes
// dotnet add package Microsoft.EntityFrameworkCore.Sqlite
// dotnet add package Microsoft.EntityFrameworkCore.Tools

// 2. Crear AppDbContext
public class AppDbContext : DbContext
{
    public DbSet<FaqItem> FaqItems => Set<FaqItem>();
    public DbSet<ApplicationUser> Users => Set<ApplicationUser>();
    // ...
}

// 3. Registrar en Program.cs
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlite("Data Source=Data/coderag.db"));

// 4. Implementar IFaqStore usando AppDbContext
```

### 4.2 Agregar categorías como entidad propia

```csharp
public class FaqCategory
{
    public int    Id          { get; set; }
    public string Name        { get; set; } = "";
    public string Description { get; set; } = "";
    public int    SortOrder   { get; set; }
}
```

### 4.3 Render de Markdown en respuestas

Agregar [Markdig](https://github.com/xoofx/markdig) para renderizar el campo `Answer` como HTML:

```csharp
// dotnet add package Markdig
@Html.Raw(Markdig.Markdown.ToHtml(item.Answer))
```

### 4.4 Búsqueda full-text

Agregar un endpoint de búsqueda simple sobre `Question` y `Answer`:

```csharp
// FaqController
[HttpGet, AllowAnonymous]
public IActionResult Search(string q)
{
    var results = _store.GetPublished()
        .Where(x => x.Question.Contains(q, StringComparison.OrdinalIgnoreCase)
                 || x.Answer.Contains(q, StringComparison.OrdinalIgnoreCase))
        .ToList();
    return View(results);
}
```

### 4.5 Generación asistida por IA

Agregar un botón "Generate answer with AI" en el formulario Create que llame a `RagService.QueryAsync(question)` y pre-rellene el campo Answer con la respuesta:

```csharp
// FaqController
[HttpPost, Authorize]
public async Task<IActionResult> GenerateDraft(string question)
{
    var lang = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    var rag  = await _rag.QueryAsync(question, lang);
    return Json(new { answer = rag.Answer });
}
```

### 4.6 Otros campos recomendados para `FaqItem`

```csharp
public int    ViewCount   { get; set; }       // contador de vistas
public int    UpvoteCount { get; set; }       // útil / no útil
public string Tags        { get; set; } = ""; // "dispatch,units,event"
public string RelatedUrls { get; set; } = ""; // links a código fuente
```

---

## 5. Solución de problemas comunes

### El chat devuelve error de conexión a Ollama

- Verificar que Ollama esté corriendo: `ollama list`
- Confirmar que `BaseUrl` en `appsettings.json` coincide con la URL real
- Por defecto Ollama escucha solo en `localhost`; si la app corre en otro host, configurar `OLLAMA_HOST=0.0.0.0` en el servidor Ollama

### La búsqueda no devuelve resultados

- La colección debe existir en Qdrant y tener puntos indexados. Verificar en el dashboard: `http://localhost:6333/dashboard`
- El modelo de embedding en `Ollama:EmbeddingModel` debe ser el mismo que se usó al indexar con `CodeRAG.Indexer`
- Si se cambió el modelo, re-ejecutar el indexer y actualizar `Qdrant:Collection`

### El email de verificación no llega

- En desarrollo, usar MailHog (`http://localhost:8025`) para interceptar emails
- Verificar configuración SMTP en `appsettings.json`
- Revisar logs de la aplicación para mensajes de error del `EmailService`
- Si la cuenta está bloqueada por OTP expirado, el usuario puede registrarse de nuevo con el mismo email solo si el administrador elimina la entrada de `Data/users.json`

### La respuesta del chat se corta a mitad de oración

El modelo alcanzó el límite de tokens configurado (`NumPredict`) o la ventana de contexto (`NumCtx`).

- Aumentar `NumPredict` en `appsettings.json` (recomendado: `2048` o más).
- Si el prompt es muy largo (muchos fragmentos de código), aumentar `NumCtx` a `12288` o `16384`, según la VRAM disponible.
- En modelos con contexto limitado (ej. `qwen2.5:1.5b`), reducir el número de resultados de Qdrant en `RagService.QueryAsync` (`limit: 5` en lugar de `limit: 10`).
- Verificar también que `TimeoutSeconds` sea suficiente; si el proceso se interrumpe por timeout, la respuesta llega incompleta o vacía.

### La aplicación no arranca tras un reinicio

- Verificar que `Data/users.json` y `Data/faq.json` tengan JSON válido (pueden corromperse si el proceso fue interrumpido durante una escritura)
- En caso de corrupción, renombrar o eliminar el archivo afectado (se regenera vacío)

### Los códigos OTP se pierden al reiniciar la aplicación

Comportamiento esperado. Los códigos OTP viven en memoria, no en disco. El usuario debe solicitar un nuevo código haciendo click en "Resend code".

### Una corrida del indexer sobre un directorio específico borra datos de Qdrant de otros módulos

Problema del formato anterior del state store: sin el campo `File`, la detección de borrados comparaba todo el state contra los chunks de la corrida parcial, marcando como "eliminados" los chunks de otros directorios.

Con la versión actual del indexer esto está resuelto automáticamente usando `--include`. Ver [sección 6.2](#62-corrida-parcial-por-directorio---include).

Si el state store todavía está en formato anterior (solo hashes), hacer primero una corrida completa sin `--include` para migrar el formato y garantizar que todos los `File` estén correctamente poblados.

### El indexer re-indexa todo aunque no hubo cambios en el código

El archivo de state store no fue encontrado. Causas posibles:

- **Actualización del indexer:** el archivo de state cambió de nombre de `index_state_{modelo}.json` a `index_state_{colección}.json`. La primera corrida post-actualización siempre re-indexa. Es seguro — es una operación de upsert.
- **Colección diferente:** al usar `--collection` por primera vez, el state para esa colección aún no existe. Normal en la primera corrida.
- **State eliminado manualmente:** para recuperar el estado, restaurar el archivo `index_state_{colección}.json` desde backup, o aceptar la re-indexación completa.

### El indexer no encuentra archivos en el directorio especificado con `--include`

- Verificar que la ruta sea absoluta y exista.
- La ruta en `--include` debe ser un subdirectorio del `RootPath` (o coincidir con él).
- Los archivos en subcarpetas `bin`, `obj`, `.vs`, `.git`, `packages`, `node_modules` o `TestResults` siempre se excluyen, independientemente de `--include`.

---

## 6. CodeRAG.Indexer — Ejecución de la ingesta

El indexer analiza el código fuente con Roslyn, genera embeddings con Ollama y los guarda en Qdrant. Es un ejecutable de consola independiente de `CodeRAG.Web`.

### 6.1 Corrida completa

Procesa todo el árbol de directorios a partir de `RootPath` (configurado en `appsettings.json` del indexer) o del primer argumento posicional.

```
# Usa RootPath de appsettings.json
CodeRAG.Indexer.exe

# Root explícito
CodeRAG.Indexer.exe C:\Source\MiApp
```

Salida de consola al iniciar:

```
=== STARTING INGESTION ===
Root    : C:\Source\MiApp
Model   : bge-m3
Vectors : 1024
Mode    : FULL
```

En una corrida completa, los chunks que existían en la corrida anterior pero ya no están en el código fuente se **borran automáticamente** de Qdrant y del state store.

---

### 6.2 Corrida parcial por directorio (`--include`)

Permite procesar solo uno o varios subdirectorios del codebase sin interferir con los chunks de otros módulos ya indexados en Qdrant.

```
# Un directorio
CodeRAG.Indexer.exe --include C:\Source\MiApp\Modules\Dispatch

# Varios directorios
CodeRAG.Indexer.exe --include C:\Source\MiApp\Modules\Dispatch ^
                    --include C:\Source\MiApp\Modules\Units

# Combinado con root explícito
CodeRAG.Indexer.exe C:\Source\MiApp ^
                    --include C:\Source\MiApp\Modules\Dispatch
```

> Las rutas en `--include` deben ser absolutas. Se normalizan con `Path.GetFullPath` al arrancar.

Salida de consola al iniciar:

```
=== STARTING INGESTION ===
Root    : C:\Source\MiApp
Model   : bge-m3
Vectors : 1024
Mode    : PARTIAL (2 directorio(s))
  --include C:\Source\MiApp\Modules\Dispatch
  --include C:\Source\MiApp\Modules\Units
```

**Qué ocurre internamente en modo parcial:**

1. `FileCrawler` devuelve solo los archivos `.cs` cuya ruta comienza con alguno de los directorios incluidos.
2. El indexer procesa (upsert) únicamente los chunks de esos archivos.
3. La purga de chunks eliminados se limita al mismo scope: solo se borran de Qdrant los chunks que estaban indexados de esos directorios y ya no existen en el código fuente.
4. Los chunks de todos los demás módulos permanecen intactos en Qdrant y en el state store.

---

### 6.3 Selección de colección (`--collection`)

Por defecto el indexer escribe en la colección derivada del modelo de embeddings (`code_chunks_{modelo}`). Este comportamiento puede sobreescribirse a tres niveles, en orden de prioridad:

| Prioridad | Fuente | Ejemplo |
|---|---|---|
| 1 (mayor) | Argumento `--collection` en CLI | `--collection code_chunks_tasks` |
| 2 | `Indexer:Qdrant:Collection` en `appsettings.json` | `"Collection": "code_chunks_tasks"` |
| 3 (menor) | Derivado del modelo de embeddings | `code_chunks_bge-m3` (cuando los anteriores están vacíos) |

```
# Colección por defecto (derivada del modelo)
CodeRAG.Indexer.exe

# Colección explícita por CLI (máxima prioridad)
CodeRAG.Indexer.exe --collection code_chunks_tasks

# Combinado con corrida parcial
CodeRAG.Indexer.exe --include C:\Source\App\Modules\Tasks ^
                    --collection code_chunks_tasks
```

El log de inicio indica qué colección se usa y por qué:

```
=== STARTING INGESTION ===
Root       : C:\Source\MiApp
Model      : bge-m3
Vectors    : 1024
Collection : code_chunks_bge-m3   [derived]
```

```
Collection : code_chunks_tasks     [--collection]
Collection : code_chunks_tasks     [appsettings]
```

**Cada colección tiene su propio state store.** Al usar `--collection`, el indexer carga y escribe el archivo `index_state_{colección}.json` correspondiente, manteniendo historiales incrementales independientes por colección. No hay interferencia entre ellas.

> **Caso de uso típico:** Se tienen soluciones de propósito específico que se quieren indexar en su propia colección Qdrant para consultas separadas desde la UI. Se ejecuta el indexer con `--collection` apuntando a cada colección y se agrega la entrada en `CodeRAG:Qdrant:Collections` del `appsettings.json` del web para que aparezca en el selector.

---

### 6.4 State store

El state store es un archivo JSON en el directorio de trabajo del indexer, nombrado por la colección efectiva:

```
index_state_code_chunks_bge-m3.json   ← colección derivada del modelo
index_state_code_chunks_tasks.json    ← colección explícita
```

Formato actual:

```json
{
  "a1b2c3d4-e5f6-7890-abcd-ef1234567890": {
    "Hash": "3FA85F64A2B7E38B...",
    "File": "C:\\Source\\MiApp\\Modules\\Dispatch\\DispatchEngine.cs"
  }
}
```

| Campo | Descripción |
|---|---|
| Clave (UUID) | ID del chunk — `SHA256(file\|clase\|firma)` formateado como UUID RFC 4122 |
| `Hash` | SHA256 del código fuente del método. Si cambia → el chunk se re-embeds y se hace upsert en Qdrant |
| `File` | Ruta absoluta del archivo. Permite scopear la purga en corridas parciales |

**Migración desde el formato anterior** (solo hash como string): al primer arranque del indexer con la versión actual, el state store se convierte automáticamente. Los `File` quedan vacíos hasta que cada archivo sea re-procesado (corrida completa o corrida parcial que incluya ese directorio). Durante la migración no se borra ningún chunk de Qdrant.

> **Nota de actualización:** en versiones anteriores el archivo de estado se nombraba `index_state_{modelo}.json` (ej. `index_state_bge-m3.json`). Ahora se nombra por la colección efectiva (`index_state_code_chunks_bge-m3.json`). La primera corrida con la versión actualizada no encontrará el archivo antiguo y tratará todos los chunks como nuevos (re-indexación completa de esa colección). Los datos en Qdrant no se pierden — solo se re-generan los embeddings.

---

### 6.5 Detección y purga de chunks eliminados

El indexer detecta qué métodos fueron eliminados del código fuente comparando los IDs del state store contra los IDs de la corrida actual.

| Modo | Candidatos a purga |
|---|---|
| **Completo** | Todos los IDs del state store que no aparecen en la corrida actual |
| **Parcial (`--include`)** | Solo los IDs cuyo `File` cae dentro de alguno de los directorios incluidos **y** que no aparecen en la corrida actual |

Esto evita el problema de que una corrida parcial elimine chunks de partes del codebase que no fueron procesadas.

---

### 6.6 Buenas prácticas

**¿Cuándo usar corrida completa?**
- Primera indexación del codebase.
- Tras un refactor grande que mueve clases entre módulos.
- Cuando se cambia el modelo de embedding (requiere re-indexar todo y actualizar `Qdrant:Collection`).
- Mantenimiento periódico para asegurar consistencia total.

**¿Cuándo usar `--include`?**
- Se modificó un módulo específico y se quiere propagar los cambios rápidamente sin esperar a indexar todo el codebase.
- El codebase es muy grande y una corrida completa tarda mucho.
- Se está desarrollando activamente en un área y se quieren actualizaciones frecuentes.

**¿Cuándo usar `--collection`?**
- Se tiene una solución de propósito específico (tareas, módulos de negocio acotados) que conviene mantener separada del codebase principal para evitar ruido en las búsquedas.
- Se quiere probar un nuevo modelo de embeddings en paralelo sin afectar la colección en producción.
- Se puede combinar con `--include` para actualizar solo un directorio dentro de la colección específica.

**Flujo recomendado para colecciones dedicadas:**
1. Ejecutar: `CodeRAG.Indexer.exe C:\Source\App\Tasks --collection code_chunks_tasks`
2. Agregar en `appsettings.json` del web:
   ```json
   { "Name": "code_chunks_tasks", "Alias": "Tareas Específicas" }
   ```
3. El selector de colección aparecerá automáticamente en la UI del chat.

**Primera corrida después de actualizar el indexer:**
El archivo de state store fue renombrado de `index_state_{modelo}.json` a `index_state_{colección}.json`. La primera corrida no encontrará el archivo anterior y re-indexará todo. Esto es seguro: los datos en Qdrant se actualizan por upsert.

**Regenerar el state store desde cero:**
Eliminar `index_state_{colección}.json` correspondiente. El indexer tratará todos los chunks como nuevos y hará upsert de todo. Útil si el state se corrompe o se quiere forzar una re-indexación completa de una colección específica.

---

*Generado para CodeRAG — .NET 9 / ASP.NET Core MVC + CodeRAG.Indexer*
