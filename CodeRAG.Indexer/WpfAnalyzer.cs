using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeRAG.Indexer.Analysis
{
    public class WpfAnalyzer
    {
        public List<WpfBinding> Extract(Project project)
        {
            var result = new List<WpfBinding>();

            foreach (var document in project.Documents)
            {
                var root = document.GetSyntaxRootAsync().Result;

                if (root == null)
                    continue;

                var xamlNodes = root.DescendantNodes()
                    .OfType<XmlAttributeSyntax>()
                    .Where(a => a.ToString().Contains("Binding"));

                foreach (var binding in xamlNodes)
                {
                    result.Add(new WpfBinding
                    {
                        Raw = binding.ToString()
                    });
                }
            }

            return result;
        }
    }

    public class WpfBinding
    {
        public string Raw { get; set; } = "";
    }
}