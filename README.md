# CodeRAG

Sistema de consulta en lenguaje natural sobre un codebase legacy en C#, mediante búsqueda semántica (RAG) con modelos locales. Todo el procesamiento ocurre en la red local — ningún código ni pregunta sale hacia servicios externos.

El proyecto está compuesto por dos aplicaciones:

| Aplicación | Qué hace |
|---|---|
| **CodeRAG.Indexer** | Herramienta de consola que analiza el código fuente C# y lo indexa en una base de datos vectorial (Qdrant). |
| **CodeRAG.Web** | Aplicación web donde los usuarios inician sesión y hacen preguntas sobre el código en español o inglés. |

📄 Para arquitectura, configuración avanzada, servicios internos y solución de problemas técnicos, ver **[DOCUMENTACION_TECNICA.md](./DOCUMENTACION_TECNICA.md)**.

---

## Guía de usuario

Esta sección cubre el uso de **CodeRAG.Web**, la aplicación con la que interactúan los usuarios finales.

### 1. Registro de cuenta

1. Ir a `/Account/Register`.
2. Ingresar el email corporativo y una contraseña (mínimo 8 caracteres), y confirmarla.
3. Presionar **"Send verification code"**.

Se envía un código de 6 dígitos al correo indicado y se redirige automáticamente a la pantalla de verificación. Si el email ya está registrado, el sistema lo indica sin crear una cuenta duplicada.

### 2. Verificación de email (OTP)

1. En `/Account/Verify`, revisar el correo recibido (incluyendo spam).
2. Ingresar los 6 dígitos.
3. Presionar **"Verify"**.

El código vence a los 10 minutos. Si expiró o no llegó, usar **"Resend code"** para generar uno nuevo. Al verificar correctamente, la sesión se inicia sola y se redirige al Chat.

### 3. Inicio de sesión

En `/Account/Login`, ingresar email y contraseña y presionar **"Sign in"**. La sesión queda activa por 12 horas. Si la cuenta aún no fue verificada, se reenvía un código y se redirige a la verificación.

### 4. Chat con el codebase

Pantalla `/Chat` (requiere sesión activa). Permite preguntar en lenguaje natural sobre el código indexado, por ejemplo:

- *¿Cómo funciona el despacho de unidades?*
- *¿Qué hace el método `AddUnit` en `UnitsViewModel`?*
- *¿Qué clases implementan `IAuthService`?*

**Cómo usarlo:**

1. Escribir la pregunta y presionar **"Ask"**.
2. La respuesta generada aparece en la tarjeta **Answer**.
3. Debajo se listan los **Code sources**: los fragmentos de código reales que el sistema usó como contexto para responder.

**Selector de colección:** si hay más de una colección de código configurada, aparecen botones sobre el área de pregunta (uno por colección, identificados por su alias). Permite dirigir la pregunta a un subconjunto específico del codebase.

> El chat no tiene memoria entre preguntas: cada consulta es independiente.

### 5. Módulo FAQ

Pantalla `/Faq`. Documenta respuestas a preguntas frecuentes sobre el sistema.

- **Sin sesión:** solo se ven los ítems publicados, agrupados por categoría.
- **Con sesión:** además se ven los borradores (etiqueta "Draft"), y aparecen botones **Edit**, **Delete** y **"+ New item"**.

Para crear un ítem: completar **Question**, **Answer**, **Category**, marcar **"Publish immediately"** si corresponde, y presionar **Save**. Delete pide confirmación antes de borrar.

### 6. Selector de idioma

Botones **ES** / **EN** en la barra superior. Cambian toda la interfaz y el idioma en que responde el chat, sin importar en qué idioma esté escrita la pregunta. La preferencia se guarda en una cookie por 1 año.

### 7. Cierre de sesión

Botón **"Cerrar sesión" / "Sign out"** en la barra superior. La sesión también expira automáticamente a las 12 horas.

---

## Requisitos para ejecutar el sistema

Antes de usar la aplicación web, deben estar corriendo:

- **Ollama** (`localhost:11434`) con los modelos `bge-m3` (embeddings) y `qwen2.5` (respuestas de chat).
- **Qdrant** (puerto gRPC `6334`) con la colección ya generada por `CodeRAG.Indexer`.
- Un servidor **SMTP** para el envío de los códigos de verificación.

El proceso de indexado del código fuente (`CodeRAG.Indexer`) se ejecuta por separado, antes de usar el chat, y se describe en la [documentación técnica](./DOCUMENTACION_TECNICA.md#6-coderagindexer--ejecución-de-la-ingesta).

## Licencia

Este proyecto se distribuye bajo licencia [Apache License 2.0](./LICENSE).
