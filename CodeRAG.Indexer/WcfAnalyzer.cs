using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeRAG.Indexer.Analysis
{
    public class WcfAnalyzer
    {
        public List<WcfService> Extract(Project project)
        {
            var services = new List<WcfService>();

            foreach (var document in project.Documents)
            {
                var rootTask = document.GetSyntaxRootAsync().Result;
                var model = document.GetSemanticModelAsync().Result;

                if (rootTask == null || model == null)
                    continue;

                var interfaces = rootTask
                    .DescendantNodes()
                    .OfType<InterfaceDeclarationSyntax>();

                foreach (var iface in interfaces)
                {
                    var symbol = model.GetDeclaredSymbol(iface);

                    if (symbol == null)
                        continue;

                    bool isService = symbol
                        .GetAttributes()
                        .Any(a => a.AttributeClass?.Name == "ServiceContractAttribute");

                    if (!isService)
                        continue;

                    var operations = iface.Members
                        .OfType<MethodDeclarationSyntax>()
                        .Select(m => m.Identifier.Text)
                        .ToList();

                    services.Add(new WcfService
                    {
                        Name = iface.Identifier.Text,
                        Operations = operations
                    });
                }
            }

            return services;
        }
    }

    public class WcfService
    {
        public string Name { get; set; } = "";
        public List<string> Operations { get; set; } = new();
    }
}