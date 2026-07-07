using System.Security.Cryptography;
using System.Text;

namespace VWare.Crawler.Service.Diagnostics
{
    public static class Hashing
    {
        public static string ComputeSha256(string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            using var sha = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(value);
            var hash = sha.ComputeHash(bytes);
            return ConvertToHex(hash);
        }

        private static string ConvertToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes)
            {
                sb.Append(b.ToString("x2"));
            }
            return sb.ToString();
        }
    }
}
