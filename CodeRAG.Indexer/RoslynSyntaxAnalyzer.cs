using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using CodeRAG.Indexer.Models;
using CodeRAG.Indexer.Utils;

namespace CodeRAG.Indexer.Roslyn
{
    /// <summary>
    /// Analiza archivos .cs usando únicamente el árbol sintáctico de Roslyn.
    /// No requiere MSBuildWorkspace ni compilación — compatible con cualquier
    /// versión de .NET incluyendo proyectos legados .NET Framework 4.x.
    /// </summary>
    public class RoslynSyntaxAnalyzer
    {
        private static readonly HashSet<string> IgnoredFiles =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "Reference.cs"
            };

        private static readonly string[] IgnoredSuffixes =
        {
            ".Designer.cs",
            ".g.cs",
            ".generated.cs",
            ".g.i.cs"
        };

        public int FilesProcessed { get; private set; }
        public int FilesFailed    { get; private set; }

        public List<CodeChunk> AnalyzeFile(string filePath)
        {
            var chunks = new List<CodeChunk>();

            if (!File.Exists(filePath))
                return chunks;

            var fileName = Path.GetFileName(filePath);

            if (IgnoredFiles.Contains(fileName))
                return chunks;

            if (IgnoredSuffixes.Any(s =>
                    fileName.EndsWith(s, StringComparison.OrdinalIgnoreCase)))
                return chunks;

            try
            {
                var source      = File.ReadAllText(filePath);
                var tree        = CSharpSyntaxTree.ParseText(source);
                var root        = tree.GetCompilationUnitRoot();
                var projectName = ResolveProjectName(filePath);

                foreach (var cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
                {
                    var classChunks = AnalyzeClass(cls, filePath, projectName);
                    chunks.AddRange(classChunks);
                }

                FilesProcessed++;
            }
            catch (Exception ex)
            {
                FilesFailed++;
                Console.WriteLine($"[WARN] SyntaxAnalyzer skip {filePath}: {ex.Message}");
            }

            return chunks;
        }

        private static string ResolveProjectName(string filePath)
        {
            var dir = Path.GetDirectoryName(filePath);

            while (!string.IsNullOrEmpty(dir))
            {
                var csproj = Directory
                    .EnumerateFiles(dir, "*.csproj", SearchOption.TopDirectoryOnly)
                    .FirstOrDefault();

                if (csproj != null)
                    return Path.GetFileNameWithoutExtension(csproj);

                dir = Path.GetDirectoryName(dir);
            }

            return string.Empty;
        }

        private static List<CodeChunk> AnalyzeClass(
            ClassDeclarationSyntax cls,
            string filePath,
            string projectName)
        {
            var chunks = new List<CodeChunk>();

            var namespaceName = cls.Ancestors()
                .OfType<BaseNamespaceDeclarationSyntax>()
                .FirstOrDefault()
                ?.Name.ToString()
                ?? string.Empty;

            var (baseType, interfaces) = ExtractInheritance(cls);

            var classAttributes = ExtractAttributes(cls.AttributeLists);

            foreach (var method in cls.Members.OfType<MethodDeclarationSyntax>())
            {
                var methodName   = method.Identifier.Text;
                var returnType   = method.ReturnType.ToString();
                var signature    = BuildSignature(method);
                var parameters   = method.ParameterList.Parameters
                    .Select(p => p.ToString())
                    .ToList();
                var isAsync      = method.Modifiers.Any(m => m.IsKind(SyntaxKind.AsyncKeyword));
                var sourceCode   = method.ToFullString();
                var linesOfCode  = sourceCode.Split('\n').Length;

                var methodAttributes = ExtractAttributes(method.AttributeLists);
                var allAttributes    = classAttributes
                    .Concat(methodAttributes)
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList();

                var calledMethods = method
                    .DescendantNodes()
                    .OfType<InvocationExpressionSyntax>()
                    .Select(ExtractInvocationName)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList();

                chunks.Add(new CodeChunk
                {
                    Id = ChunkIdGenerator.Create(filePath, cls.Identifier.Text, signature),

                    Project                  = projectName,
                    File                     = filePath,
                    Namespace                = namespaceName,
                    ClassName                = cls.Identifier.Text,
                    FullyQualifiedClassName  = string.IsNullOrEmpty(namespaceName)
                                                ? cls.Identifier.Text
                                                : $"{namespaceName}.{cls.Identifier.Text}",
                    FullyQualifiedMethodName = string.IsNullOrEmpty(namespaceName)
                                                ? $"{cls.Identifier.Text}.{methodName}"
                                                : $"{namespaceName}.{cls.Identifier.Text}.{methodName}",
                    BaseType                 = baseType,
                    Interfaces               = interfaces,
                    Attributes               = allAttributes,
                    MethodName               = methodName,
                    Signature                = signature,
                    ReturnType               = returnType,
                    Parameters               = parameters,
                    IsAsync                  = isAsync,
                    LinesOfCode              = linesOfCode,
                    SourceCode               = sourceCode,
                    CalledMethods            = calledMethods!
                });
            }

            return chunks;
        }

        private static (string baseType, List<string> interfaces) ExtractInheritance(
            ClassDeclarationSyntax cls)
        {
            var baseType   = string.Empty;
            var interfaces = new List<string>();

            if (cls.BaseList == null)
                return (baseType, interfaces);

            var types = cls.BaseList.Types
                .Select(t => t.Type.ToString())
                .ToList();

            if (types.Count == 0)
                return (baseType, interfaces);

            // Heurística: el primer tipo en mayúscula que no empieza con I es la clase base
            var first = types[0];
            if (!first.StartsWith("I") || first.Length > 1 && !char.IsUpper(first[1]))
                baseType = first;
            else
                interfaces.Add(first);

            foreach (var t in types.Skip(1))
                interfaces.Add(t);

            return (baseType, interfaces.Distinct().OrderBy(x => x).ToList());
        }

        private static List<string> ExtractAttributes(
            SyntaxList<AttributeListSyntax> attributeLists)
        {
            return attributeLists
                .SelectMany(al => al.Attributes)
                .Select(a => a.Name.ToString())
                .Distinct()
                .OrderBy(x => x)
                .ToList();
        }

        private static string BuildSignature(MethodDeclarationSyntax method)
        {
            var modifiers  = method.Modifiers.ToString();
            var returnType = method.ReturnType.ToString();
            var name       = method.Identifier.Text;
            var parameters = method.ParameterList.ToString();

            return string.IsNullOrWhiteSpace(modifiers)
                ? $"{returnType} {name}{parameters}"
                : $"{modifiers} {returnType} {name}{parameters}";
        }

        private static string? ExtractInvocationName(InvocationExpressionSyntax inv)
        {
            return inv.Expression switch
            {
                MemberAccessExpressionSyntax ma => ma.Name.Identifier.Text,
                IdentifierNameSyntax id          => id.Identifier.Text,
                _                                => null
            };
        }
    }
}
