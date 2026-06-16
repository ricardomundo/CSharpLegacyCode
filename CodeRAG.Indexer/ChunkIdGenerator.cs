using System.Security.Cryptography;
using System.Text;

namespace CodeRAG.Indexer.Utils
{
    public static class ChunkIdGenerator
    {
        public static string Create(
            string file,
            string className,
            string signature)
        {
            var raw =
                $"{file}|{className}|{signature}";

            var bytes =
                SHA256.HashData(
                    Encoding.UTF8.GetBytes(raw));

            // Qdrant requires RFC 4122 UUID format; use the first 16 bytes (128 bits)
            // of the SHA-256 hash — enough entropy for uniqueness within any codebase.
            var hex = Convert.ToHexString(bytes).ToLowerInvariant();
            return $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..32]}";
        }
    }
}
