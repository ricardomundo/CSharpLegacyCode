using System.Net.Http;
using System.Net.Http.Json;

using CodeRAG.Indexer.Configuration;

namespace CodeRAG.Indexer.Vector
{
    public class EmbeddingService
    {
        private readonly HttpClient _http;
        private readonly string     _model;
        private readonly string     _endpoint;

        public EmbeddingService(OllamaConfig config)
        {
            _http     = new HttpClient();
            _model    = config.EmbeddingModel;
            _endpoint = $"{config.BaseUrl.TrimEnd('/')}/api/embeddings";
        }

        public async Task<float[]> GetEmbeddingAsync(string text)
        {
            var response = await _http.PostAsJsonAsync(
                _endpoint,
                new { model = _model, prompt = text });

            response.EnsureSuccessStatusCode();

            var json = await response.Content
                .ReadFromJsonAsync<OllamaEmbeddingResponse>();

            return json!.embedding;
        }

        private class OllamaEmbeddingResponse
        {
            public float[] embedding { get; set; } = Array.Empty<float>();
        }
    }
}
