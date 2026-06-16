namespace CodeRAG.Web.Configuration
{
    public class CodeRagConfig
    {
        public OllamaOptions Ollama { get; set; } = new();
        public QdrantOptions Qdrant { get; set; } = new();
        public SmtpOptions   Smtp   { get; set; } = new();
        public AuthOptions   Auth   { get; set; } = new();
    }

    /// <summary>
    /// Entrada de colección Qdrant con alias de usuario.
    /// Configurable en appsettings.json bajo CodeRAG:Qdrant:Collections.
    /// </summary>
    public class CollectionEntry
    {
        public string Name  { get; set; } = "";   // nombre real en Qdrant
        public string Alias { get; set; } = "";   // etiqueta para la UI
    }

    public class OllamaOptions
    {
        public string BaseUrl        { get; set; } = "http://localhost:11434";
        public string EmbeddingModel { get; set; } = "bge-m3";
        public string LlmModel       { get; set; } = "qwen2.5";
        public int    VectorSize     { get; set; } = 1024;
        public int    NumPredict     { get; set; } = 2048;
        public int    NumCtx         { get; set; } = 8192;
        public int    TimeoutSeconds { get; set; } = 300;
    }

    public class QdrantOptions
    {
        public string Host       { get; set; } = "localhost";
        public int    Port       { get; set; } = 6334;
        /// <summary>
        /// Colección por defecto (compatibilidad con configuraciones anteriores
        /// que no usen la lista Collections).
        /// </summary>
        public string Collection { get; set; } = "code_chunks_bge-m3";

        /// <summary>
        /// Lista de colecciones disponibles con sus alias para la UI.
        /// Si está vacía, se usa Collection como única opción.
        /// </summary>
        public List<CollectionEntry> Collections { get; set; } = new();

        /// <summary>
        /// Colecciones efectivas: la lista configurada o el valor único de Collection
        /// como fallback, garantizando siempre al menos una entrada.
        /// </summary>
        public IReadOnlyList<CollectionEntry> EffectiveCollections =>
            Collections.Count > 0
                ? Collections
                : new List<CollectionEntry>
                  {
                      new() { Name = Collection, Alias = Collection }
                  };
    }

    public class SmtpOptions
    {
        public string Host     { get; set; } = "localhost";
        public int    Port     { get; set; } = 25;
        public string User     { get; set; } = "";
        public string Password { get; set; } = "";
        public string From     { get; set; } = "coderag@company.com";
        public bool   UseSsl   { get; set; } = false;
    }

    public class AuthOptions
    {
        public int CookieExpireHours { get; set; } = 12;
        public int CodeExpireMinutes { get; set; } = 10;
    }
}
