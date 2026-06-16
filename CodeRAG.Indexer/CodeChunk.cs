using System.Collections.Generic;

namespace CodeRAG.Indexer.Models
{
    /// <summary>
    /// Unidad indexable de código.
    /// Normalmente representa un método.
    /// </summary>
    public class CodeChunk
    {
        /// <summary>
        /// Identificador único y estable.
        /// Recomendado:
        /// SHA256(file|class|signature)
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Texto enriquecido utilizado para embeddings.
        /// Se genera antes de enviar a Ollama.
        /// </summary>
        public string EmbeddingText { get; set; } = "";

        /// <summary>
        /// Proyecto al que pertenece el método.
        /// </summary>
        public string Project { get; set; } = "";

        /// <summary>
        /// Ruta física del archivo fuente.
        /// </summary>
        public string File { get; set; } = "";

        /// <summary>
        /// Namespace completo.
        /// Ej:
        /// Company.Product.Services
        /// </summary>
        public string Namespace { get; set; } = "";

        /// <summary>
        /// Nombre simple de la clase.
        /// Ej:
        /// CustomerService
        /// </summary>
        public string ClassName { get; set; } = "";

        /// <summary>
        /// Nombre completamente calificado de la clase.
        /// Ej:
        /// Company.Product.Services.CustomerService
        /// </summary>
        public string FullyQualifiedClassName { get; set; } = "";

        /// <summary>
        /// Clase base.
        /// Ej:
        /// ServiceBase
        /// UserControl
        /// Window
        /// DbContext
        /// ViewModelBase
        /// </summary>
        public string BaseType { get; set; } = "";

        /// <summary>
        /// Interfaces implementadas por la clase.
        /// </summary>
        public List<string> Interfaces { get; set; } = new();

        /// <summary>
        /// Atributos encontrados en clase y método.
        /// </summary>
        public List<string> Attributes { get; set; } = new();

        /// <summary>
        /// Nombre simple del método.
        /// Ej:
        /// SaveCustomer
        /// </summary>
        public string MethodName { get; set; } = "";

        /// <summary>
        /// Nombre completamente calificado del método.
        /// Ej:
        /// Company.Product.Services.CustomerService.SaveCustomer(int)
        /// </summary>
        public string FullyQualifiedMethodName { get; set; } = "";

        /// <summary>
        /// Firma completa.
        /// Ej:
        /// public async Task<Customer> SaveCustomer(int id)
        /// </summary>
        public string Signature { get; set; } = "";

        /// <summary>
        /// Tipo de retorno.
        /// Ej:
        /// void
        /// bool
        /// Customer
        /// Task<Customer>
        /// </summary>
        public string ReturnType { get; set; } = "";

        /// <summary>
        /// Lista de parámetros.
        /// Ej:
        /// int customerId
        /// string username
        /// CancellationToken token
        /// </summary>
        public List<string> Parameters { get; set; } = new();

        /// <summary>
        /// Indica si el método es async.
        /// </summary>
        public bool IsAsync { get; set; }

        /// <summary>
        /// Número aproximado de líneas del método.
        /// Muy útil para ranking y retrieval.
        /// </summary>
        public int LinesOfCode { get; set; }

        /// <summary>
        /// Código completo del método.
        /// </summary>
        public string SourceCode { get; set; } = "";

        /// <summary>
        /// Métodos invocados dentro del cuerpo.
        /// Preferentemente Fully Qualified Name cuando Roslyn
        /// pueda resolverlos.
        /// </summary>
        public List<string> CalledMethods { get; set; } = new();
    }
}