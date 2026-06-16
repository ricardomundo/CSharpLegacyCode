using System;
using CodeRAG.Indexer.Models;

namespace CodeRAG.Indexer.Reporting
{
    public static class ReportPrinter
    {
        public static void Print(IngestionReport report)
        {
            Console.WriteLine();
            Console.WriteLine("====================================");
            Console.WriteLine("        INGESTION REPORT");
            Console.WriteLine("====================================");

            // =========================
            // SOURCE DISCOVERY
            // =========================
            Console.WriteLine();
            Console.WriteLine("[Sources]");
            Console.WriteLine($"Solutions Found: {report.SolutionsFound}");

            // =========================
            // ROSLYN
            // =========================
            Console.WriteLine();
            Console.WriteLine("[Roslyn]");

            Console.WriteLine($"Solutions Loaded : {report.RoslynSolutionsLoaded}");
            Console.WriteLine($"Solutions Failed : {report.RoslynSolutionsFailed}");

            Console.WriteLine($"Projects Loaded  : {report.RoslynProjectsLoaded}");
            Console.WriteLine($"Projects Failed  : {report.RoslynProjectsFailed}");

            Console.WriteLine($"Files Processed  : {report.RoslynFilesProcessed}");

            // =========================
            // FALLBACK
            // =========================
            Console.WriteLine();
            Console.WriteLine("[Fallback]");
            Console.WriteLine($"Files Processed  : {report.FallbackFilesProcessed}");

            // =========================
            // PIPELINE
            // =========================
            Console.WriteLine();
            Console.WriteLine("[Pipeline]");
            Console.WriteLine($"Chunks Generated : {report.ChunksGenerated}");
            Console.WriteLine($"Graph Edges      : {report.GraphEdges}");

            // =========================
            // VECTOR DB
            // =========================
            Console.WriteLine();
            Console.WriteLine("[Vector DB]");
            Console.WriteLine($"Indexed Vectors  : {report.IndexedVectors}");
            Console.WriteLine($"Failed Vectors   : {report.FailedVectors}");

            // =========================
            // SUMMARY HEALTH SCORE (simple)
            // =========================
            Console.WriteLine();
            Console.WriteLine("[Health]");

            var totalProjects =
                report.RoslynProjectsLoaded + report.RoslynProjectsFailed;

            var projectSuccessRate =
                totalProjects == 0
                    ? 0
                    : (double)report.RoslynProjectsLoaded / totalProjects * 100;

            Console.WriteLine($"Project Success Rate: {projectSuccessRate:F2}%");

            var vectorSuccessRate =
                (report.IndexedVectors + report.FailedVectors) == 0
                    ? 0
                    : (double)report.IndexedVectors /
                      (report.IndexedVectors + report.FailedVectors) * 100;

            Console.WriteLine($"Vector Success Rate  : {vectorSuccessRate:F2}%");

            Console.WriteLine();
            Console.WriteLine("====================================");
            Console.WriteLine("             END REPORT");
            Console.WriteLine("====================================");
        }
    }
}