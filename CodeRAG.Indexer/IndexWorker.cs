using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

using CodeRAG.Indexer.Models;
using CodeRAG.Indexer.State;
using CodeRAG.Indexer.Vector;

namespace CodeRAG.Indexer.Pipeline
{
    public class IndexWorker
    {
        private readonly EmbeddingService _embedding;
        private readonly QdrantService    _qdrant;
        private readonly IndexStateStore  _state;

        public int Indexed { get; private set; }
        public int Skipped { get; private set; }
        public int Deleted { get; private set; }
        public int Failed  { get; private set; }

        public IndexWorker(
            EmbeddingService embedding,
            QdrantService    qdrant,
            IndexStateStore  state)
        {
            _embedding = embedding;
            _qdrant    = qdrant;
            _state     = state;
        }

        public async Task ProcessAsync(CodeChunk chunk)
        {
            try
            {
                var contentHash = ComputeHash(chunk.SourceCode);
                var existing    = _state.GetHash(chunk.Id);

                if (existing == contentHash)
                {
                    Skipped++;
                    return;
                }

                chunk.EmbeddingText = CodeChunkEmbeddingBuilder.BuildEmbeddingText(chunk);

                var vector = await _embedding.GetEmbeddingAsync(chunk.EmbeddingText);

                await _qdrant.UpsertAsync(chunk.Id, vector, chunk);

                // Guardar hash + ruta para poder scopear borrados por directorio
                _state.Set(chunk.Id, contentHash, chunk.File);

                Indexed++;
            }
            catch (Exception ex)
            {
                Failed++;
                Console.WriteLine($"[ERROR] {chunk.ClassName}.{chunk.MethodName}: {ex.Message}");
            }
        }

        /// <summary>
        /// Detecta y borra de Qdrant los chunks que ya no existen en el código fuente.
        ///
        /// En corridas parciales (--include), pasar <paramref name="includeDirs"/> para
        /// limitar la detección al scope procesado y no tocar chunks de otros directorios.
        /// </summary>
        public async Task PurgeDeletedAsync(
            IEnumerable<string> currentChunkIds,
            IReadOnlyList<string>? includeDirs = null)
        {
            var deletedIds = _state.DetectDeleted(currentChunkIds, includeDirs);

            foreach (var id in deletedIds)
            {
                try
                {
                    await _qdrant.DeleteAsync(id);
                    _state.Remove(id);
                    Deleted++;
                    Console.WriteLine($"[DELETED] {id}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ERROR] Delete {id}: {ex.Message}");
                }
            }
        }

        private static string ComputeHash(string content)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
            return Convert.ToHexString(bytes);
        }
    }
}
