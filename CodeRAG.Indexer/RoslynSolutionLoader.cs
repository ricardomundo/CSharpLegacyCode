using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;

using CodeRAG.Indexer.Models;
using CodeRAG.Indexer.Utils;

namespace CodeRAG.Indexer.Roslyn
{
    public class RoslynSolutionLoader
    {
        // MSBuildLocator MUST be registered before any MSBuildWorkspace is created.
        // Placing it inside AnalyzeSolutionAsync is too late once assemblies are loaded.
        static RoslynSolutionLoader()
        {
            if (!MSBuildLocator.IsRegistered)
                MSBuildLocator.RegisterDefaults();
        }

        private static readonly Dictionary<string, string> WorkspaceProperties =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["Configuration"]              = "Debug",
                ["Platform"]                   = "Any CPU",
                ["DesignTimeBuild"]            = "true",
                ["BuildingInsideVisualStudio"] = "true",
                ["SkipCompilerExecution"]      = "true",
                ["ProvideCommandLineArgs"]     = "true",
            };

        public IngestionReport Report { get; } = new();

        public async Task<List<CodeChunk>> AnalyzeSolutionAsync(string solutionPath)
        {
            var chunks = new List<CodeChunk>();

            Console.WriteLine($"Loading solution: {solutionPath}");

            var projectsToAnalyze = new List<Project>();

            // Primary path: open the .sln
            using (var workspace = CreateWorkspace())
            {
                try
                {
                    var solution = await workspace.OpenSolutionAsync(solutionPath);
                    Console.WriteLine($"Projects found via .sln: {solution.Projects.Count()}");

                    if (solution.Projects.Any())
                    {
                        projectsToAnalyze.AddRange(solution.Projects);
                        Report.RoslynSolutionsLoaded++;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[WARN] OpenSolutionAsync failed: {ex.Message}");
                }
            }

            // Fallback: if .sln loaded 0 projects open each .csproj with a FRESH workspace.
            // Reusing a crashed workspace causes InvalidOperationException in the BuildHost.
            if (projectsToAnalyze.Count == 0)
            {
                Console.WriteLine("[INFO] No projects from .sln. Activating per-project fallback...");

                var loaded = await LoadProjectsDirectlyAsync(solutionPath);

                if (loaded.Count > 0)
                {
                    projectsToAnalyze.AddRange(loaded);
                    Report.RoslynSolutionsLoaded++;
                }
                else
                {
                    Report.RoslynSolutionsFailed++;
                    Report.FailedSolutions.Add(solutionPath);
                    Console.WriteLine($"[SKIP SOLUTION - NO PROJECTS FOUND] {solutionPath}");
                    return chunks;
                }
            }

            Console.WriteLine($"Total projects to process: {projectsToAnalyze.Count}");

            foreach (var project in projectsToAnalyze)
            {
                try
                {
                    Console.WriteLine($"Analyzing project: {project.Name}");
                    var projectChunks = await AnalyzeProjectSafe(project);
                    chunks.AddRange(projectChunks);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SKIP PROJECT] {project.Name} => {ex.Message}");
                }
            }

            return chunks;
        }

        // Each .csproj gets its own workspace to prevent BuildHost state corruption
        // from propagating across projects when loading .NET 4.8 solutions.
        private async Task<List<Project>> LoadProjectsDirectlyAsync(string solutionPath)
        {
            var result = new List<Project>();

            var solutionDirectory = Path.GetDirectoryName(solutionPath);
            if (string.IsNullOrEmpty(solutionDirectory) || !Directory.Exists(solutionDirectory))
                return result;

            var csprojFiles = Directory.GetFiles(solutionDirectory, "*.csproj", SearchOption.AllDirectories);
            Console.WriteLine($"Found {csprojFiles.Length} .csproj files in directory.");

            foreach (var csprojPath in csprojFiles)
            {
                using var projectWorkspace = CreateWorkspace();

                try
                {
                    Console.WriteLine($"Attempting to load project: {csprojPath}");
                    var project = await projectWorkspace.OpenProjectAsync(csprojPath);

                    if (project != null)
                        result.Add(project);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[WARN] Failed to load project {csprojPath}: {ex.Message}");
                }
            }

            return result;
        }

        private static MSBuildWorkspace CreateWorkspace()
        {
            var workspace = MSBuildWorkspace.Create(WorkspaceProperties);

            workspace.WorkspaceFailed += (s, e) =>
            {
                var message = e.Diagnostic.Message;

                if (message.Contains("no es compatible", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("is not compatible", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("shutting down", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("not responding", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                Console.WriteLine($"[WARN] Workspace: {message}");
            };

            return workspace;
        }

        private async Task<List<CodeChunk>> AnalyzeProjectSafe(Project project)
        {
            var result = new List<CodeChunk>();

            Report.RoslynProjectsLoaded++;

            Compilation? compilation = null;

            try
            {
                compilation = await project.GetCompilationAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Compilation failed: {project.Name} => {ex.Message}");
            }

            if (compilation == null)
            {
                Report.RoslynProjectsFailed++;
                Report.FailedProjects.Add(project.Name);
                Console.WriteLine($"[SKIP] No compilation: {project.Name}");
                return result;
            }

            foreach (var document in project.Documents)
            {
                Report.RoslynFilesProcessed++;

                try
                {
                    var root = await document.GetSyntaxRootAsync();
                    if (root == null) continue;

                    var semanticModel = await document.GetSemanticModelAsync();
                    if (semanticModel == null) continue;

                    foreach (var cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
                    {
                        var classSymbol = semanticModel.GetDeclaredSymbol(cls);
                        var namespaceName = classSymbol?.ContainingNamespace?.ToDisplayString() ?? string.Empty;

                        foreach (var method in cls.Members.OfType<MethodDeclarationSyntax>())
                        {
                            try
                            {
                                result.Add(BuildChunk(project, document, semanticModel, cls, method, namespaceName));
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"[WARN] Method skip {method.Identifier.Text}: {ex.Message}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[WARN] Document skip {document.Name}: {ex.Message}");
                }
            }

            return result;
        }

        private static CodeChunk BuildChunk(
            Project project,
            Document document,
            SemanticModel semanticModel,
            ClassDeclarationSyntax cls,
            MethodDeclarationSyntax method,
            string namespaceName)
        {
            var methodSymbol = semanticModel.GetDeclaredSymbol(method) as IMethodSymbol;
            var classSymbol  = semanticModel.GetDeclaredSymbol(cls)    as INamedTypeSymbol;

            var calledMethods = method
                .DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Select(inv =>
                {
                    try
                    {
                        return semanticModel.GetSymbolInfo(inv).Symbol as IMethodSymbol;
                    }
                    catch { return null; }
                })
                .Where(s => s != null)
                .Select(s => s!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat))
                .Distinct()
                .OrderBy(x => x)
                .ToList();

            var baseType = classSymbol?.BaseType?.ToDisplayString() ?? string.Empty;
            if (baseType is "object" or "System.Object") baseType = string.Empty;

            var interfaces = classSymbol?.Interfaces
                .Select(i => i.ToDisplayString())
                .Distinct().OrderBy(x => x).ToList()
                ?? new List<string>();

            var attributes = cls.AttributeLists
                .Concat(method.AttributeLists)
                .SelectMany(a => a.Attributes)
                .Select(a => a.Name.ToString())
                .Distinct().OrderBy(x => x).ToList();

            return new CodeChunk
            {
                Id = ChunkIdGenerator.Create(
                    document.FilePath ?? string.Empty,
                    cls.Identifier.Text,
                    methodSymbol?.ToDisplayString() ?? method.Identifier.Text),

                Project                  = project.Name,
                File                     = document.FilePath ?? string.Empty,
                Namespace                = namespaceName,
                ClassName                = cls.Identifier.Text,
                FullyQualifiedClassName  = classSymbol?.ToDisplayString() ?? $"{namespaceName}.{cls.Identifier.Text}",
                FullyQualifiedMethodName = methodSymbol?.ToDisplayString() ?? $"{namespaceName}.{cls.Identifier.Text}.{method.Identifier.Text}",
                BaseType                 = baseType,
                Interfaces               = interfaces,
                Attributes               = attributes,
                MethodName               = method.Identifier.Text,
                Signature                = methodSymbol?.ToDisplayString() ?? method.Identifier.Text,
                ReturnType               = methodSymbol?.ReturnType?.ToDisplayString() ?? method.ReturnType.ToString(),
                Parameters               = methodSymbol?.Parameters
                    .Select(p => $"{p.Type.ToDisplayString()} {p.Name}").ToList()
                    ?? method.ParameterList.Parameters.Select(p => p.ToString()).ToList(),
                IsAsync      = method.Modifiers.Any(m => m.Text == "async"),
                LinesOfCode  = method.GetText().Lines.Count,
                SourceCode   = method.ToFullString(),
                CalledMethods = calledMethods
            };
        }
    }
}
