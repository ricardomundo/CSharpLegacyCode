namespace CodeRAG.Web.Models.ViewModels
{
    public class ChatViewModel
    {
        public string       Question           { get; set; } = "";
        public RagResponse? Response           { get; set; }
        public string?      ErrorMessage       { get; set; }
        /// <summary>
        /// Nombre real (no alias) de la colección Qdrant seleccionada por el usuario.
        /// </summary>
        public string?      SelectedCollection { get; set; }
    }
}
