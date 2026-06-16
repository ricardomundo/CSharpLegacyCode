using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Qdrant.Client;
using Qdrant.Client.Grpc;
using CodeRAG.Web.Configuration;
using CodeRAG.Web.Models;

namespace CodeRAG.Web.Services
{
    public interface IRagService
    {
        Task<RagResponse> QueryAsync(
            string  question,
            string  language   = "es",
            string? collection = null);
    }

    public class RagService : IRagService
    {
        private readonly HttpClient      _http;
        private readonly OllamaOptions   _ollama;
        private readonly QdrantClient    _qdrant;
        private readonly string          _defaultCollection;

        public RagService(OllamaOptions ollama, QdrantOptions qdrant)
        {
            _http              = new HttpClient { Timeout = TimeSpan.FromSeconds(ollama.TimeoutSeconds) };
            _ollama            = ollama;
            _qdrant            = new QdrantClient(qdrant.Host, qdrant.Port);
            _defaultCollection = qdrant.Collection;
        }

        public async Task<RagResponse> QueryAsync(
            string  question,
            string  language   = "es",
            string? collection = null)
        {
            var targetCollection = string.IsNullOrWhiteSpace(collection)
                ? _defaultCollection
                : collection;

            // 1. Embedding de la pregunta
            var vector = await GetEmbeddingAsync(question);

            // 2. Búsqueda en Qdrant — top 10
            var results = await _qdrant.SearchAsync(
                targetCollection,
                vector,
                limit: 10,
                payloadSelector: true);

            // 3. Construir contexto y sources
            var sources  = new List<CodeChunkResult>();
            var context  = new StringBuilder();

            foreach (var r in results)
            {
                var p = r.Payload;

                var chunk = new CodeChunkResult
                {
                    Project    = GetString(p, "project"),
                    Namespace  = GetString(p, "namespace"),
                    ClassName  = GetString(p, "class"),
                    MethodName = GetString(p, "method"),
                    Signature  = GetString(p, "signature"),
                    File       = GetString(p, "file"),
                    Code       = GetString(p, "code"),
                    Score      = r.Score
                };

                sources.Add(chunk);

                context.AppendLine($"// {chunk.FullyQualified()}");
                context.AppendLine(chunk.Code);
                context.AppendLine();
            }

            // 4. Generar respuesta con qwen2.5
            var answer = await GenerateAnswerAsync(question, context.ToString(), language);

            return new RagResponse { Answer = answer, Sources = sources };
        }

        private async Task<float[]> GetEmbeddingAsync(string text)
        {
            var response = await _http.PostAsJsonAsync(
                $"{_ollama.BaseUrl.TrimEnd('/')}/api/embeddings",
                new { model = _ollama.EmbeddingModel, prompt = text });

            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadFromJsonAsync<OllamaEmbeddingResponse>();
            return json!.embedding;
        }

        private async Task<string> GenerateAnswerAsync(string question, string context, string language)
        {
            var (system, contextLabel, questionLabel, answerLabel) = language == "en"
                ? ("You are a senior software engineer analyzing a legacy C# codebase.\n" +
                   "Use the following code snippets as context to answer the question.\n" +
                   "Respond in English. Be concise and technical. If the answer is not in the context, say so clearly.",
                   "CONTEXT", "QUESTION", "ANSWER")
                : ("Eres un ingeniero de software senior analizando un codebase legacy de C#.\n" +
                   "Usa los fragmentos de código como contexto para responder la pregunta.\n" +
                   "Responde en español. Sé conciso y técnico. Si la respuesta no está en el contexto, indícalo claramente.",
                   "CONTEXTO", "PREGUNTA", "RESPUESTA");

            var prompt = $"""
                {system}

                {contextLabel}:
                {context}

                {questionLabel}: {question}

                {answerLabel}:
                """;

            var payload = new
            {
                model   = _ollama.LlmModel,
                prompt  = prompt,
                stream  = false,
                options = new
                {
                    num_predict = _ollama.NumPredict,
                    num_ctx     = _ollama.NumCtx,
                    temperature = 0.1   // deterministic for code analysis
                }
            };

            var response = await _http.PostAsJsonAsync(
                $"{_ollama.BaseUrl.TrimEnd('/')}/api/generate",
                payload);

            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadFromJsonAsync<OllamaGenerateResponse>();
            return json?.response ?? "";
        }

        private static string GetString(
            Google.Protobuf.Collections.MapField<string, Value> payload,
            string key)
        {
            return payload.TryGetValue(key, out var v) ? v.StringValue : "";
        }

        private class OllamaEmbeddingResponse
        {
            public float[] embedding { get; set; } = Array.Empty<float>();
        }

        private class OllamaGenerateResponse
        {
            public string response { get; set; } = "";
        }
    }

    file static class CodeChunkResultExtensions
    {
        public static string FullyQualified(this CodeChunkResult c) =>
            string.IsNullOrEmpty(c.Namespace)
                ? $"{c.ClassName}.{c.MethodName}"
                : $"{c.Namespace}.{c.ClassName}.{c.MethodName}";
    }
}
