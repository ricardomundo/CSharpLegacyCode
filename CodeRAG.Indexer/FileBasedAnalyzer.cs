using CodeRAG.Indexer.Models;
using CodeRAG.Indexer.Utils;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodeRAG.Indexer.Fallback
{
    public class FileBasedAnalyzer
    {
        // =====================================
        // class CustomerService : ServiceBase, ICustomerService
        // =====================================
        private static readonly Regex ClassRegex =
            new(
                @"class\s+(\w+)(?:\s*:\s*([^{]+))?",
                RegexOptions.Compiled);

        // =====================================
        // public Customer Save(
        // private static string Build(
        // =====================================
        private static readonly Regex MethodRegex =
            new(
                @"(public|private|protected|internal)\s+([\w<>\[\],\.\?]+)\s+(\w+)\s*\((.*?)\)",
                RegexOptions.Compiled);

        // =====================================
        // [ServiceContract]
        // [OperationContract]
        // =====================================
        private static readonly Regex AttributeRegex =
            new(
                @"^\s*\[(.*?)\]",
                RegexOptions.Compiled);

        // =====================================
        // Save(
        // Validate(
        // repository.Save(
        // =====================================
        private static readonly Regex InvocationRegex =
            new(
                @"([a-zA-Z_]\w*)\s*\(",
                RegexOptions.Compiled);

        private static readonly HashSet<string> IgnoredInvocations =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "if",
                "for",
                "foreach",
                "while",
                "switch",
                "catch",
                "lock",
                "using",
                "return",
                "nameof",
                "typeof",
                "base",
                "this"
            };

        public List<CodeChunk> AnalyzeFile(string filePath)
        {
            var chunks = new List<CodeChunk>();

            if (!File.Exists(filePath))
                return chunks;

            // ==========================
            // Ignore generated code
            // ==========================
            var fileName = Path.GetFileName(filePath);

            if (
                fileName.EndsWith(".Designer.cs",
                    StringComparison.OrdinalIgnoreCase)
                ||
                fileName.EndsWith(".g.cs",
                    StringComparison.OrdinalIgnoreCase)
                ||
                fileName.EndsWith(".generated.cs",
                    StringComparison.OrdinalIgnoreCase)
                ||
                fileName.EndsWith(".g.i.cs",
                    StringComparison.OrdinalIgnoreCase)
                ||
                fileName.Equals("Reference.cs",
                    StringComparison.OrdinalIgnoreCase))
            {
                return chunks;
            }

            var lines = File.ReadAllLines(filePath);

            string currentClass = "Unknown";
            string namespaceName = "";
            string baseType = "";

            var interfaces = new List<string>();
            var pendingAttributes = new List<string>();

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];

                // ==========================
                // Namespace
                // ==========================
                if (line.Contains("namespace "))
                {
                    namespaceName = line
                        .Replace("namespace", "")
                        .Trim();
                }

                // ==========================
                // Attributes
                // ==========================
                var attributeMatch =
                    AttributeRegex.Match(line);

                if (attributeMatch.Success)
                {
                    pendingAttributes.Add(
                        attributeMatch.Groups[1].Value.Trim());

                    continue;
                }

                // ==========================
                // Class
                // ==========================
                var classMatch =
                    ClassRegex.Match(line);

                if (classMatch.Success)
                {
                    currentClass =
                        classMatch.Groups[1].Value;

                    baseType = "";
                    interfaces.Clear();

                    var inheritance =
                        classMatch.Groups[2].Value?.Trim();

                    if (!string.IsNullOrWhiteSpace(inheritance))
                    {
                        var types = inheritance
                            .Split(
                                ',',
                                StringSplitOptions.RemoveEmptyEntries)
                            .Select(x => x.Trim())
                            .ToList();

                        if (types.Count == 1)
                        {
                            if (types[0].StartsWith("I"))
                            {
                                interfaces.Add(types[0]);
                            }
                            else
                            {
                                baseType = types[0];
                            }
                        }
                        else if (types.Count > 1)
                        {
                            baseType = types[0];

                            interfaces = types
                                .Skip(1)
                                .ToList();
                        }
                    }

                    continue;
                }

                // ==========================
                // Method
                // ==========================
                var methodMatch =
                    MethodRegex.Match(line);

                if (!methodMatch.Success)
                    continue;

                var returnType =
                    methodMatch.Groups[2].Value.Trim();

                var methodName =
                    methodMatch.Groups[3].Value.Trim();

                var parametersRaw =
                    methodMatch.Groups[4].Value.Trim();

                var parameters =
                    ParseParameters(parametersRaw);

                var signature =
                    line.Trim();

                var sourceCode =
                    ExtractMethodBody(lines, i);

                var calledMethods =
                    ExtractCalledMethods(sourceCode)
                        .Where(x =>
                            !string.Equals(
                                x,
                                methodName,
                                StringComparison.OrdinalIgnoreCase))
                        .ToList();

                var chunk = new CodeChunk
                {
                    Id = ChunkIdGenerator.Create(
                        filePath,
                        currentClass,
                        signature),

                    Project = "Legacy-Fallback",

                    File = filePath,

                    Namespace = namespaceName,

                    ClassName = currentClass,

                    BaseType = baseType,

                    Interfaces = interfaces
                        .Distinct()
                        .OrderBy(x => x)
                        .ToList(),

                    Attributes = pendingAttributes
                        .Distinct()
                        .OrderBy(x => x)
                        .ToList(),

                    MethodName = methodName,

                    Signature = signature,

                    ReturnType = returnType,

                    Parameters = parameters,

                    SourceCode = sourceCode,

                    CalledMethods = calledMethods
                };

                chunks.Add(chunk);

                pendingAttributes.Clear();
            }

            return chunks;
        }

        private static List<string> ParseParameters(
            string parametersRaw)
        {
            if (string.IsNullOrWhiteSpace(parametersRaw))
            {
                return new List<string>();
            }

            return parametersRaw
                .Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();
        }

        private static string ExtractMethodBody(
            string[] lines,
            int startLine)
        {
            var result = new List<string>();

            int braceCount = 0;
            bool foundOpeningBrace = false;

            for (int i = startLine; i < lines.Length; i++)
            {
                var current = lines[i];

                result.Add(current);

                foreach (var c in current)
                {
                    if (c == '{')
                    {
                        braceCount++;
                        foundOpeningBrace = true;
                    }

                    if (c == '}')
                    {
                        braceCount--;
                    }
                }

                if (foundOpeningBrace && braceCount == 0)
                    break;
            }

            return string.Join(
                Environment.NewLine,
                result);
        }

        private static List<string> ExtractCalledMethods(
            string sourceCode)
        {
            var result =
                new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);

            foreach (Match match in InvocationRegex.Matches(sourceCode))
            {
                var methodName =
                    match.Groups[1].Value;

                if (IgnoredInvocations.Contains(methodName))
                    continue;

                result.Add(methodName);
            }

            return result
                .OrderBy(x => x)
                .ToList();
        }
    }
}