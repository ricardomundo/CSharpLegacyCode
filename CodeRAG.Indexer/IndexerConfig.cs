namespace CodeRAG.Indexer.Configuration
{
    public class IndexerConfig
    {
        public string RootPath { get; set; } = string.Empty;
        public OllamaConfig Ollama { get; set; } = new();
        public QdrantConfig Qdrant { get; set; } = new();
    }

    public class OllamaConfig
    {
        public string BaseUrl       { get; set; } = "http://localhost:11434";
        public string EmbeddingModel { get; set; } = "bge-m3";
        public int    VectorSize    { get; set; } = 1024;
    }

    public class QdrantConfig
    {
        public string  Host       { get; set; } = "localhost";
        public int     Port       { get; set; } = 6334;

        /// <summary>
        /// Colección explícita. Vacío/null = derivar del modelo de embeddings.
        /// Puede sobreescribirse en appsettings.json o con --collection en CLI.
        /// </summary>
        public string? Collection { get; set; } = null;

        /// <summary>
        /// Resuelve el nombre efectivo de colección:
        /// prioridad 1 → <paramref name="overrideArg"/> (--collection CLI)
        /// prioridad 2 → Collection de appsettings.json
        /// prioridad 3 → derivado del modelo (code_chunks_{model})
        /// </summary>
        public string ResolveCollection(string embeddingModel, string? overrideArg = null)
        {
            if (!string.IsNullOrWhiteSpace(overrideArg))
                return overrideArg!;

            if (!string.IsNullOrWhiteSpace(Collection))
                return Collection!;

            return $"code_chunks_{embeddingModel.ToLowerInvariant().Replace("/", "-")}";
        }
    }
}
