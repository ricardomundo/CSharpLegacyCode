using System.Collections.Concurrent;
using CodeRAG.Web.Configuration;
using CodeRAG.Web.Models;

namespace CodeRAG.Web.Services
{
    public interface IAuthService
    {
        string GenerateCode(string email);
        bool ValidateCode(string email, string code);
    }

    public class AuthService : IAuthService
    {
        private readonly ConcurrentDictionary<string, PendingVerification> _pending = new();
        private readonly AuthOptions _options;

        public AuthService(AuthOptions options) => _options = options;

        public string GenerateCode(string email)
        {
            var code = Random.Shared.Next(100000, 999999).ToString();

            _pending[email.ToLowerInvariant()] = new PendingVerification
            {
                Email     = email.ToLowerInvariant(),
                Code      = code,
                ExpiresAt = DateTime.UtcNow.AddMinutes(_options.CodeExpireMinutes)
            };

            return code;
        }

        public bool ValidateCode(string email, string code)
        {
            var key = email.ToLowerInvariant();

            if (!_pending.TryGetValue(key, out var pending))
                return false;

            if (pending.IsExpired || pending.Code != code)
                return false;

            _pending.TryRemove(key, out _);
            return true;
        }
    }
}
