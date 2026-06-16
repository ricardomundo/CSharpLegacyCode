using System;
using System.Linq;
using System.Collections.Generic;

using CodeRAG.Indexer.Models;

namespace CodeRAG.Indexer.Vector
{
    public static class CodeChunkEmbeddingBuilder
    {
        public static string BuildEmbeddingText(CodeChunk c)
        {
            return $@"
PROJECT
{c.Project}

NAMESPACE
{c.Namespace}

CLASS
{c.ClassName}

BASE TYPE
{SafeValue(c.BaseType)}

INTERFACES
{FormatList(c.Interfaces)}

ATTRIBUTES
{FormatList(c.Attributes)}

METHOD
{c.MethodName}

SIGNATURE
{c.Signature}

RETURN TYPE
{SafeValue(c.ReturnType)}

PARAMETERS
{FormatList(c.Parameters)}

CALLS
{FormatCalls(c)}

CODE
{NormalizeCode(c.SourceCode)}
";
        }

        // =========================
        // Calls formatting
        // =========================
        private static string FormatCalls(CodeChunk c)
        {
            if (c.CalledMethods == null ||
                c.CalledMethods.Count == 0)
            {
                return "None";
            }

            return string.Join(
                Environment.NewLine,
                c.CalledMethods
                    .Distinct()
                    .Take(50));
        }

        // =========================
        // Generic list formatter
        // =========================
        private static string FormatList(
            IEnumerable<string>? values)
        {
            if (values == null)
                return "None";

            var list = values
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            if (list.Count == 0)
                return "None";

            return string.Join(
                Environment.NewLine,
                list);
        }

        // =========================
        // Null protection
        // =========================
        private static string SafeValue(
            string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? "None"
                : value;
        }

        // =========================
        // Code normalization
        // =========================
        private static string NormalizeCode(
            string? code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return string.Empty;

            return code
                .Replace("\r\n", "\n")
                .Replace("\t", "    ")
                .Trim();
        }
    }
}