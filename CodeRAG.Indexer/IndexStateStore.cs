using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CodeRAG.Indexer.State
{
    /// <summary>
    /// Entrada del state store: hash del código fuente + ruta del archivo de origen.
    /// La ruta permite scopear la detección de borrados a directorios específicos.
    /// </summary>
    public class StateEntry
    {
        public string Hash { get; set; } = "";
        public string File { get; set; } = "";
    }

    public class IndexStateStore
    {
        private readonly string _filePath;
        private ConcurrentDictionary<string, StateEntry> _state = new();

        public IndexStateStore(string collectionName)
        {
            var safeName = collectionName
                .ToLowerInvariant()
                .Replace("/", "-")
                .Replace(":", "-");

            _filePath = $"index_state_{safeName}.json";
            Load();
        }

        public string? GetHash(string chunkId) =>
            _state.TryGetValue(chunkId, out var e) ? e.Hash : null;

        public void Set(string chunkId, string contentHash, string file) =>
            _state[chunkId] = new StateEntry { Hash = contentHash, File = file };

        public void Remove(string chunkId) =>
            _state.TryRemove(chunkId, out _);

        /// <summary>
        /// Devuelve IDs que estaban en el estado anterior pero ya no existen en
        /// el conjunto actual de chunks.
        ///
        /// Cuando se pasa <paramref name="includeDirs"/> (corrida parcial por
        /// directorio), solo se consideran candidatos a borrado los chunks cuyo
        /// archivo de origen cae dentro de alguno de esos directorios. Esto evita
        /// que una corrida parcial elimine chunks de otras partes del codebase.
        /// </summary>
        public IReadOnlyList<string> DetectDeleted(
            IEnumerable<string> currentChunkIds,
            IReadOnlyList<string>? includeDirs = null)
        {
            var current = new HashSet<string>(currentChunkIds);

            return _state
                .Where(kv =>
                {
                    // Si el chunk sigue existiendo en esta corrida → no borrar
                    if (current.Contains(kv.Key))
                        return false;

                    // Corrida parcial: solo borrar chunks del scope incluido
                    if (includeDirs is { Count: > 0 })
                    {
                        var file = kv.Value.File;
                        return includeDirs.Any(dir =>
                            file.StartsWith(dir, StringComparison.OrdinalIgnoreCase));
                    }

                    // Corrida completa: borrar todo lo que no apareció
                    return true;
                })
                .Select(kv => kv.Key)
                .ToList();
        }

        public void Save()
        {
            var json = JsonSerializer.Serialize(_state, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(_filePath, json);
        }

        private void Load()
        {
            if (!File.Exists(_filePath))
                return;

            var json = File.ReadAllText(_filePath);

            // Intentar formato nuevo: { "id": { "Hash": "...", "File": "..." } }
            try
            {
                var loaded = JsonSerializer.Deserialize<ConcurrentDictionary<string, StateEntry>>(json);
                if (loaded != null)
                {
                    _state = loaded;
                    return;
                }
            }
            catch { /* formato antiguo, continúa abajo */ }

            // Migrar desde formato antiguo: { "id": "hexhash" }
            try
            {
                var old = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (old != null)
                {
                    _state = new ConcurrentDictionary<string, StateEntry>(
                        old.ToDictionary(
                            kv => kv.Key,
                            kv => new StateEntry { Hash = kv.Value, File = "" }));

                    Console.WriteLine(
                        "[STATE] Estado migrado al nuevo formato (file paths vacíos hasta la próxima corrida completa).");
                    return;
                }
            }
            catch { }

            Console.WriteLine("[WARN] No se pudo cargar el state store — comenzando desde cero.");
            _state = new ConcurrentDictionary<string, StateEntry>();
        }
    }
}
