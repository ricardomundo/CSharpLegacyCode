namespace CodeRAG.Web.Models
{
    public class PendingVerification
    {
        public string Email     { get; set; } = "";
        public string Code      { get; set; } = "";
        public DateTime ExpiresAt { get; set; }
        public bool IsExpired => DateTime.UtcNow > ExpiresAt;
    }

    public class ChatMessage
    {
        public string Role    { get; set; } = "user"; // user | assistant
        public string Content { get; set; } = "";
        public DateTime At   { get; set; } = DateTime.UtcNow;
    }

    public class CodeChunkResult
    {
        public string Project    { get; set; } = "";
        public string Namespace  { get; set; } = "";
        public string ClassName  { get; set; } = "";
        public string MethodName { get; set; } = "";
        public string Signature  { get; set; } = "";
        public string File       { get; set; } = "";
        public string Code       { get; set; } = "";
        public double Score      { get; set; }
    }

    public class RagResponse
    {
        public string Answer                    { get; set; } = "";
        public List<CodeChunkResult> Sources    { get; set; } = new();
    }
}
