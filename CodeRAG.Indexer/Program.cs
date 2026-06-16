using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Collections.Generic;

using Microsoft.Extensions.Configuration;

using CodeRAG.Indexer.Configuration;
using CodeRAG.Indexer.Crawling;
using CodeRAG.Indexer.Roslyn;
using CodeRAG.Indexer.Graph;
using CodeRAG.Indexer.Vector;
using CodeRAG.Indexer.Models;
using CodeRAG.Indexer.Reporting;
using CodeRAG.Indexer.State;
using CodeRAG.Indexer.Pipeline;

namespace CodeRAG.Test
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            // =========================
            // CONFIG
            // =========================
            var config = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false)
                .Build()
                .GetSection("Indexer")
                .Get<IndexerConfig>()!;

            // =========================
            // ARG PARSING
            // Uso:
            //   CodeRAG.Indexer [rootPath] [--include dir] [--collection name]
            //
            // Ejemplos:
            //   CodeRAG.Indexer
            //   CodeRAG.Indexer C:\Source\App
            //   CodeRAG.Indexer --include C:\Source\App\Modules\Dispatch
            //   CodeRAG.Indexer --collection code_chunks_tasks
            //   CodeRAG.Indexer C:\Source\App --include C:\Source\App\Modules\X --collection code_chunks_tasks
            // =========================
            string? rootPathArg    = null;
            string? collectionArg  = null;
            var     includeDirs    = new List<string>();

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].Equals("--include", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < args.Length)
                {
                    var dir = Path.GetFullPath(args[++i]);
                    includeDirs.Add(dir);
                }
                else if (args[i].Equals("--collection", StringComparison.OrdinalIgnoreCase)
                    && i + 1 < args.Length)
                {
                    collectionArg = args[++i];
                }
                else if (!args[i].StartsWith("--", StringComparison.Ordinal))
                {
                    rootPathArg = args[i];
                }
            }

            var rootPath          = rootPathArg ?? config.RootPath;
            var effectiveCollection = config.Qdrant.ResolveCollection(config.Ollama.EmbeddingModel, collectionArg);
            bool isPartial        = includeDirs.Count > 0;

            Console.WriteLine("=== STARTING INGESTION ===");
            Console.WriteLine($"Root       : {rootPath}");
            Console.WriteLine($"Model      : {config.Ollama.EmbeddingModel}");
            Console.WriteLine($"Vectors    : {config.Ollama.VectorSize}");
            Console.WriteLine($"Collection : {effectiveCollection}"
                + (collectionArg != null ? " [--collection]"
                   : !string.IsNullOrWhiteSpace(config.Qdrant.Collection) ? " [appsettings]"
                   : " [derived]"));

            if (isPartial)
            {
                Console.WriteLine($"Mode    : PARTIAL ({includeDirs.Count} directorio(s))");
                foreach (var d in includeDirs)
                    Console.WriteLine($"  --include {d}");
            }
            else
            {
                Console.WriteLine("Mode    : FULL");
            }

            // =========================
            // 1. CRAWLER
            // =========================
            var crawler = new FileCrawler();
            var crawl   = crawler.Crawl(rootPath, isPartial ? includeDirs : null);

            var report = new IngestionReport
            {
                SolutionsFound = crawl.SolutionFiles.Count
            };

            Console.WriteLine("\n=== CRAWLER RESULT ===");
            Console.WriteLine($"Solutions: {crawl.SolutionFiles.Count}");
            Console.WriteLine($"Projects : {crawl.ProjectFiles.Count}");
            Console.WriteLine($"CS Files : {crawl.CsFiles.Count}");

            foreach (var w in crawl.Warnings)
                Console.WriteLine($"[WARN] {w}");

            // =========================
            // 2. SYNTAX INGESTION
            // =========================
            Console.WriteLine("\n=== SYNTAX INGESTION ===");

            var analyzer  = new RoslynSyntaxAnalyzer();
            var allChunks = new List<CodeChunk>();

            int totalFiles = crawl.CsFiles.Count;
            int fileIndex  = 0;

            foreach (var file in crawl.CsFiles)
            {
                fileIndex++;

                try
                {
                    var chunks = analyzer.AnalyzeFile(file);
                    if (chunks.Count > 0)
                        allChunks.AddRange(chunks);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[WARN] {file}: {ex.Message}");
                }

                if (fileIndex % 100 == 0)
                    Console.WriteLine($"  [{fileIndex}/{totalFiles}] chunks so far: {allChunks.Count}");
            }

            report.RoslynFilesProcessed = analyzer.FilesProcessed;
            report.ChunksGenerated      = allChunks.Count;

            Console.WriteLine($"\nTotal chunks: {allChunks.Count}");

            // =========================
            // 3. GRAPH
            // =========================
            Console.WriteLine("\n=== BUILDING CODE GRAPH ===");

            var edges = new CodeGraphBuilder().BuildEdges(allChunks);
            report.GraphEdges = edges.Count;

            Console.WriteLine($"Graph edges: {edges.Count}");

            // =========================
            // 4. INCREMENTAL INDEXING
            // =========================
            Console.WriteLine("\n=== INDEXING INTO QDRANT ===");

            var embeddingService = new EmbeddingService(config.Ollama);
            var qdrantService    = new QdrantService(config.Qdrant, effectiveCollection);
            var stateStore       = new IndexStateStore(effectiveCollection);
            var worker           = new IndexWorker(embeddingService, qdrantService, stateStore);

            await qdrantService.InitializeAsync(config.Ollama.VectorSize);

            // Purgar chunks eliminados — en corrida parcial se limita al scope incluido
            await worker.PurgeDeletedAsync(
                allChunks.Select(c => c.Id),
                isPartial ? includeDirs : null);

            // Procesar chunks nuevos o modificados
            int processed = 0;

            foreach (var chunk in allChunks)
            {
                await worker.ProcessAsync(chunk);
                processed++;

                if (processed % 100 == 0)
                    Console.WriteLine($"  [{processed}/{allChunks.Count}] indexed: {worker.Indexed} skipped: {worker.Skipped}");
            }

            // Persistir estado
            stateStore.Save();

            report.IndexedVectors = worker.Indexed;
            report.FailedVectors  = worker.Failed;

            // =========================
            // 5. SUMMARY
            // =========================
            Console.WriteLine("\n=== INGESTION COMPLETE ===");
            Console.WriteLine($"Chunks   : {allChunks.Count}");
            Console.WriteLine($"Indexed  : {worker.Indexed}");
            Console.WriteLine($"Skipped  : {worker.Skipped}");
            Console.WriteLine($"Deleted  : {worker.Deleted}");
            Console.WriteLine($"Failed   : {worker.Failed}");
            Console.WriteLine($"Edges    : {edges.Count}");

            ReportPrinter.Print(report);

            // =========================
            // 6. EXPORT
            // =========================
            var json = JsonSerializer.Serialize(allChunks, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync("chunks.json", json);

            var reportJson = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync("ingestion-report.json", reportJson);

            Console.WriteLine("chunks.json + ingestion-report.json generated");
            Console.WriteLine("\n=== DONE ===");
            Console.ReadKey();
        }
    }
}
