using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace CodeRAG.Indexer.State
{
    public static class FileHasher
    {
        public static string GetFileHash(string filePath)
        {
            var content = File.ReadAllText(filePath);

            var bytes = SHA256.HashData(
                Encoding.UTF8.GetBytes(content));

            return Convert.ToHexString(bytes);
        }
    }
}