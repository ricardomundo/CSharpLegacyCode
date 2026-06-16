using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Qdrant.Client;
using Qdrant.Client.Grpc;

using CodeRAG.Indexer.Configuration;
using CodeRAG.Indexer.Models;

namespace CodeRAG.Indexer.Vector
{
    public class QdrantService
    {
        private readonly QdrantClient _client;
        private readonly string       _collection;

        public string CollectionName => _collection;

        public QdrantService(QdrantConfig config, string collectionName)
        {
            _client     = new QdrantClient(config.Host, config.Port);
            _collection = collectionName;
        }

        public async Task InitializeAsync(int vectorSize)
        {
            var exists = await _client.CollectionExistsAsync(_collection);

            if (!exists)
            {
                await _client.CreateCollectionAsync(
                    _collection,
                    new VectorParams
                    {
                        Size     = (ulong)vectorSize,
                        Distance = Distance.Cosine
                    });

                Console.WriteLine($"Qdrant collection '{_collection}' created");
            }
            else
            {
                Console.WriteLine($"Qdrant collection '{_collection}' already exists");
            }
        }

        public async Task UpsertAsync(string id, float[] vector, CodeChunk chunk)
        {
            var payload = BuildPayload(chunk);

            await _client.UpsertAsync(
                _collection,
                new List<PointStruct>
                {
                    new PointStruct
                    {
                        Id      = new PointId { Uuid = id },
                        Vectors = vector,
                        Payload = { payload }
                    }
                });
        }

        public async Task DeleteAsync(string id)
        {
            await _client.DeleteAsync(
                _collection,
                new List<PointId> { new PointId { Uuid = id } });
        }

        private static Dictionary<string, Value> BuildPayload(CodeChunk chunk)
        {
            var payload = new Dictionary<string, Value>
            {
                ["id"]          = chunk.Id,
                ["project"]     = chunk.Project,
                ["file"]        = chunk.File,
                ["namespace"]   = chunk.Namespace,
                ["class"]       = chunk.ClassName,
                ["base_type"]   = chunk.BaseType,
                ["method"]      = chunk.MethodName,
                ["signature"]   = chunk.Signature,
                ["return_type"] = chunk.ReturnType,
                ["code"]        = chunk.SourceCode
            };

            payload["interfaces"]    = CreateListValue(chunk.Interfaces);
            payload["attributes"]    = CreateListValue(chunk.Attributes);
            payload["parameters"]    = CreateListValue(chunk.Parameters);
            payload["called_methods"] = CreateListValue(chunk.CalledMethods);

            return payload;
        }

        private static Value CreateListValue(IEnumerable<string>? values)
        {
            var list = values?
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList()
                ?? new List<string>();

            return new Value
            {
                ListValue = new ListValue
                {
                    Values = { list.Select(x => new Value { StringValue = x }) }
                }
            };
        }
    }
}
