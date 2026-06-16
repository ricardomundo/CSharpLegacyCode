using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using CodeRAG.Web.Models;
using Microsoft.AspNetCore.Cryptography.KeyDerivation;

namespace CodeRAG.Web.Services
{
    public interface IUserStore
    {
        ApplicationUser? FindByEmail(string email);
        /// <summary>Returns false if email already taken.</summary>
        bool CreateUser(string email, string password);
        bool VerifyPassword(string email, string password);
        void MarkVerified(string email);
    }

    public class UserStore : IUserStore
    {
        private readonly ConcurrentDictionary<string, ApplicationUser> _users = new();
        private readonly string _filePath;

        public UserStore(IWebHostEnvironment env)
        {
            _filePath = Path.Combine(env.ContentRootPath, "Data", "users.json");
            Load();
        }

        public ApplicationUser? FindByEmail(string email) =>
            _users.TryGetValue(Normalize(email), out var u) ? u : null;

        public bool CreateUser(string email, string password)
        {
            var key = Normalize(email);
            if (_users.ContainsKey(key)) return false;

            var user = new ApplicationUser
            {
                Email        = key,
                PasswordHash = HashPassword(password),
                IsVerified   = false,
                RegisteredAt = DateTime.UtcNow
            };

            if (!_users.TryAdd(key, user)) return false;

            Save();
            return true;
        }

        public bool VerifyPassword(string email, string password)
        {
            var user = FindByEmail(email);
            return user is not null && CheckPassword(password, user.PasswordHash);
        }

        public void MarkVerified(string email)
        {
            var key = Normalize(email);
            if (_users.TryGetValue(key, out var user))
            {
                user.IsVerified = true;
                user.VerifiedAt = DateTime.UtcNow;
                Save();
            }
        }

        // ── PBKDF2-SHA256 password hashing ────────────────────────────────────

        private static string HashPassword(string password)
        {
            var salt = new byte[16];
            RandomNumberGenerator.Fill(salt);
            var hash = KeyDerivation.Pbkdf2(password, salt, KeyDerivationPrf.HMACSHA256, 100_000, 32);
            return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
        }

        private static bool CheckPassword(string password, string stored)
        {
            var parts = stored.Split(':');
            if (parts.Length != 2) return false;

            var salt         = Convert.FromBase64String(parts[0]);
            var expectedHash = Convert.FromBase64String(parts[1]);
            var actualHash   = KeyDerivation.Pbkdf2(password, salt, KeyDerivationPrf.HMACSHA256, 100_000, 32);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }

        // ── JSON persistence ──────────────────────────────────────────────────

        private void Load()
        {
            if (!File.Exists(_filePath)) return;
            try
            {
                var json  = File.ReadAllText(_filePath);
                var users = JsonSerializer.Deserialize<List<ApplicationUser>>(json) ?? [];
                foreach (var u in users) _users[u.Email] = u;
            }
            catch { /* first run or corrupted file */ }
        }

        private void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            var json = JsonSerializer.Serialize(
                _users.Values.ToList(),
                new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_filePath, json);
        }

        private static string Normalize(string email) =>
            email.Trim().ToLowerInvariant();
    }
}
