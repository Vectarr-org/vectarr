using System.Security.Cryptography;
using System.Text;

namespace Vectarr.Palooza.Classes.Projects
{
    /// <summary>
    /// Share tokens are 32 cryptographically random bytes, encoded base64url with no padding.
    /// Only the lowercase hex SHA-256 is stored. Comparison of that hash is constant-time.
    /// </summary>
    public static class ProjectShareTokens
    {
        public const int TokenByteLength = 32;
        public const int MaxTokenLength = 128;

        private static readonly string DummyHex = new('0', 64);

        public static string Create()
        {
            var bytes = RandomNumberGenerator.GetBytes(TokenByteLength);
            return Base64Url(bytes);
        }

        public static string HashHex(string token)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        /// <summary>
        /// Hashes a presented token. Tokens that are empty or longer than <see cref="MaxTokenLength"/>
        /// hash as a fixed dummy so a huge path cannot force a large SHA-256 input.
        /// </summary>
        public static string HashPresented(string? token)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > MaxTokenLength)
            {
                return DummyHex;
            }

            return HashHex(token.Trim());
        }

        public static bool FixedEquals(string? storedHex, string computedHex)
        {
            var left = Encoding.UTF8.GetBytes(storedHex is { Length: 64 } ? storedHex : DummyHex);
            var right = Encoding.UTF8.GetBytes(computedHex.Length == 64 ? computedHex : DummyHex);
            var equal = CryptographicOperations.FixedTimeEquals(left, right);
            return storedHex is { Length: 64 } && computedHex.Length == 64 && equal;
        }

        public static string CustomerPath(string token) => "/projects/" + token;

        private static string Base64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
    }
}
