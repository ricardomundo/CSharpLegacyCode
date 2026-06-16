using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CodeRAG.Indexer.Crawling
{
    public class FileCrawler
    {
        private static readonly HashSet<string> ExcludedFolders =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "bin",
                "obj",
                ".vs",
                ".git",
                "packages",
                "node_modules",
                "TestResults"
            };

        /// <summary>
        /// Recorre <paramref name="rootPath"/> en busca de archivos C# para indexar.
        ///
        /// Si se pasa <paramref name="includeDirs"/>, solo se incluyen archivos cuya
        /// ruta comienza con alguno de esos directorios (además de pasar el filtro
        /// de carpetas excluidas). Útil para corridas parciales por módulo/proyecto.
        /// </summary>
        public CrawlResult Crawl(
            string rootPath,
            IReadOnlyList<string>? includeDirs = null)
        {
            if (string.IsNullOrWhiteSpace(rootPath))
                throw new ArgumentException("Root path is required");

            if (!Directory.Exists(rootPath))
                throw new DirectoryNotFoundException(rootPath);

            var result = new CrawlResult { RootPath = rootPath };

            bool hasFilter = includeDirs is { Count: > 0 };

            if (hasFilter)
            {
                result.Warnings.Add(
                    $"Corrida parcial — {includeDirs!.Count} directorio(s) incluido(s): " +
                    string.Join(", ", includeDirs));
            }

            // =========================
            // 1. SOLUTIONS
            // =========================
            result.SolutionFiles.AddRange(
                FindSolutions(rootPath, includeDirs));

            // =========================
            // 2. PROJECTS (fallback + hybrid)
            // =========================
            result.ProjectFiles.AddRange(
                FindProjects(rootPath, includeDirs));

            // =========================
            // 3. CS FILES
            // =========================
            var csFiles = Directory
                .EnumerateFiles(rootPath, "*.cs", SearchOption.AllDirectories)
                .Where(IsAllowedPath)
                .Where(f => !hasFilter || IsInIncludedDir(f, includeDirs!))
                .ToList();

            result.CsFiles.AddRange(csFiles);

            // =========================
            // 4. WARNINGS / DIAGNOSTICS
            // =========================
            if (!result.SolutionFiles.Any())
                result.Warnings.Add("No .sln found. Roslyn mode may be limited or fallback will be used.");

            if (!result.ProjectFiles.Any())
                result.Warnings.Add("No .csproj found. File-based indexing will be used.");

            return result;
        }

        // =========================
        // SOLUTIONS
        // =========================
        private List<string> FindSolutions(string rootPath, IReadOnlyList<string>? includeDirs)
        {
            bool hasFilter = includeDirs is { Count: > 0 };

            return Directory
                .EnumerateFiles(rootPath, "*.sln", SearchOption.AllDirectories)
                .Where(IsAllowedPath)
                .Where(f => !hasFilter || IsInIncludedDir(f, includeDirs!))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // =========================
        // PROJECTS (LEGACY SAFE)
        // =========================
        private List<string> FindProjects(string rootPath, IReadOnlyList<string>? includeDirs)
        {
            bool hasFilter = includeDirs is { Count: > 0 };

            return Directory
                .EnumerateFiles(rootPath, "*.csproj", SearchOption.AllDirectories)
                .Where(IsAllowedPath)
                .Where(f => !hasFilter || IsInIncludedDir(f, includeDirs!))
                .Where(IsValidCsproj)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // =========================
        // FILTER: include dirs
        // =========================
        private static bool IsInIncludedDir(string filePath, IReadOnlyList<string> includeDirs) =>
            includeDirs.Any(dir =>
                filePath.StartsWith(dir, StringComparison.OrdinalIgnoreCase));

        // =========================
        // FILTER: valid csproj
        // =========================
        private bool IsValidCsproj(string path)
        {
            try
            {
                var text = File.ReadAllText(path);
                return !string.IsNullOrWhiteSpace(text) && text.Contains("<Project");
            }
            catch
            {
                return false;
            }
        }

        // =========================
        // PATH FILTER
        // =========================
        private bool IsAllowedPath(string path)
        {
            var parts = path.Split(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);

            return !parts.Any(p => ExcludedFolders.Contains(p));
        }
    }

    // =========================
    // RESULT MODEL (EXTENDED)
    // =========================
    public class CrawlResult
    {
        public string RootPath { get; set; } = string.Empty;

        // Roslyn entry point
        public List<string> SolutionFiles { get; } = new();

        // Hybrid / fallback entry point
        public List<string> ProjectFiles { get; } = new();

        // File-based indexing fallback
        public List<string> CsFiles { get; } = new();

        public List<string> Warnings { get; } = new();
    }
}
