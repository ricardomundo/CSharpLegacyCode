namespace CodeRAG.Web.Models
{
    /// <summary>
    /// Foundation model for the FAQ feature.
    /// Add tags, views counter, upvotes, etc. as the feature grows.
    /// </summary>
    public class FaqItem
    {
        public Guid     Id          { get; set; } = Guid.NewGuid();
        public string   Question    { get; set; } = "";
        public string   Answer      { get; set; } = "";
        public string   Category    { get; set; } = "General";
        public bool     IsPublished { get; set; } = false;
        public string   CreatedBy   { get; set; } = "";
        public DateTime CreatedAt   { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt   { get; set; } = DateTime.UtcNow;
    }
}
