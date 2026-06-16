using System.Collections.Generic;

namespace CodeRAG.Indexer.Models
{
    public class IngestionReport
    {
        // =========================
        // SOURCE DISCOVERY
        // =========================
        public int SolutionsFound { get; set; }

        // =========================
        // ROSLYN
        // =========================
        public int RoslynSolutionsLoaded { get; set; }
        public int RoslynSolutionsFailed { get; set; }

        public int RoslynProjectsLoaded { get; set; }
        public int RoslynProjectsFailed { get; set; }

        public int RoslynFilesProcessed { get; set; }

        // =========================
        // FALLBACK
        // =========================
        public int FallbackFilesProcessed { get; set; }

        // =========================
        // PIPELINE OUTPUT
        // =========================
        public int ChunksGenerated { get; set; }

        public int GraphEdges { get; set; }

        // =========================
        // VECTOR DB
        // =========================
        public int IndexedVectors { get; set; }
        public int FailedVectors { get; set; }

        // =========================
        // DEBUG / TRACKING
        // =========================
        public List<string> FailedSolutions { get; set; } = new();
        public List<string> FailedProjects { get; set; } = new();
    }
}