using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using CodeRAG.Indexer.Models;

namespace CodeRAG.Indexer.Graph
{
    public class CodeGraphBuilder
    {
        private static readonly Regex CallRegex =
            new(
                @"([a-zA-Z_][a-zA-Z0-9_]*)\.([a-zA-Z_][a-zA-Z0-9_]*)\s*\(",
                RegexOptions.Compiled);

        public List<CodeEdge> BuildEdges(
            List<CodeChunk> chunks)
        {
            var edges = new List<CodeEdge>();

            var dedupe =
                new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);

            foreach (var chunk in chunks)
            {
                var source =
                    BuildMethodKey(chunk);

                // =====================
                // Regex edges
                // =====================

                var matches =
                    CallRegex.Matches(
                        chunk.SourceCode ?? "");

                foreach (Match match in matches)
                {
                    var targetClass =
                        match.Groups[1].Value;

                    var targetMethod =
                        match.Groups[2].Value;

                    var target =
                        $"{targetClass}.{targetMethod}";

                    AddEdge(
                        edges,
                        dedupe,
                        source,
                        target,
                        chunk.File);
                }

                // =====================
                // Roslyn edges
                // =====================

                foreach (var called in chunk.CalledMethods)
                {
                    AddEdge(
                        edges,
                        dedupe,
                        source,
                        called,
                        chunk.File);
                }
            }

            return edges;
        }

        private static void AddEdge(
            List<CodeEdge> edges,
            HashSet<string> dedupe,
            string from,
            string to,
            string file)
        {
            if (string.IsNullOrWhiteSpace(to))
                return;

            var key = $"{from}|{to}";

            if (!dedupe.Add(key))
                return;

            edges.Add(
                new CodeEdge
                {
                    From = from,
                    To = to,
                    File = file
                });
        }

        private static string BuildMethodKey(
            CodeChunk chunk)
        {
            if (!string.IsNullOrWhiteSpace(
                chunk.FullyQualifiedMethodName))
            {
                return chunk.FullyQualifiedMethodName;
            }

            if (!string.IsNullOrWhiteSpace(
                chunk.Namespace))
            {
                return
                    $"{chunk.Namespace}." +
                    $"{chunk.ClassName}." +
                    $"{chunk.MethodName}";
            }

            return
                $"{chunk.ClassName}." +
                $"{chunk.MethodName}";
        }
    }

    public class CodeEdge
    {
        public string From { get; set; } = "";

        public string To { get; set; } = "";

        public string File { get; set; } = "";
    }
}