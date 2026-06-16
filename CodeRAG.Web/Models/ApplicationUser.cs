namespace CodeRAG.Web.Models
{
    public class ApplicationUser
    {
        public string    Email        { get; set; } = "";
        public string    PasswordHash { get; set; } = "";
        public bool      IsVerified   { get; set; } = false;
        public DateTime  RegisteredAt { get; set; } = DateTime.UtcNow;
        public DateTime? VerifiedAt   { get; set; }
    }
}
