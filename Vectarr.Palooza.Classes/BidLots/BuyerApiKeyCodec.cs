using System.Security.Cryptography;
using System.Text;

namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Buyer API keys. The secret is returned once. Callers persist only <see cref="Hash"/>.
    /// </summary>
    public static class BuyerApiKeyCodec
    {
        public const string SecretPrefix = "vbk_";
        public const string HeaderName = "X-Api-Key";
        public const string AuthorizationScheme = "ApiKey";

        public static BuyerApiKeyMaterial Create()
        {
            var secret = SecretPrefix + Base64Url(RandomNumberGenerator.GetBytes(32));
            return new BuyerApiKeyMaterial(secret, PrefixOf(secret), Hash(secret));
        }

        public static string PrefixOf(string secret)
        {
            return secret.Length <= 12 ? secret : secret[..12];
        }

        public static string Hash(string secret)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret))).ToLowerInvariant();
        }

        public static bool Verify(string secret, string storedHash)
        {
            var computed = Encoding.ASCII.GetBytes(Hash(secret));
            var stored = Encoding.ASCII.GetBytes(storedHash.Trim().ToLowerInvariant());
            return computed.Length == stored.Length && CryptographicOperations.FixedTimeEquals(computed, stored);
        }

        /// <summary>
        /// Reads an API key from X-Api-Key or Authorization: ApiKey. Bearer tokens are left for JWT.
        /// Returns false when the caller did not send an API key.
        /// </summary>
        public static bool TryRead(string? apiKeyHeader, string? authorizationHeader, out string? secret, out string? error)
        {
            secret = null;
            error = null;
            string? fromHeader = string.IsNullOrWhiteSpace(apiKeyHeader) ? null : apiKeyHeader.Trim();
            string? fromAuth = null;
            if (!string.IsNullOrWhiteSpace(authorizationHeader)
                && authorizationHeader.TrimStart().StartsWith(AuthorizationScheme + " ", StringComparison.OrdinalIgnoreCase))
            {
                fromAuth = authorizationHeader.Trim()[(AuthorizationScheme.Length + 1)..].Trim();
            }

            if (fromHeader == null && string.IsNullOrEmpty(fromAuth))
            {
                return false;
            }

            if (fromHeader != null && !string.IsNullOrEmpty(fromAuth)
                && !string.Equals(fromHeader, fromAuth, StringComparison.Ordinal))
            {
                error = "X-Api-Key and Authorization ApiKey do not match.";
                return true;
            }

            secret = fromHeader ?? fromAuth;
            if (string.IsNullOrEmpty(secret))
            {
                error = "API key is empty.";
                return true;
            }

            if (secret.Length > BidLotLimits.MaxApiKeyLength || !secret.StartsWith(SecretPrefix, StringComparison.Ordinal))
            {
                error = "API key is invalid.";
                return true;
            }

            return true;
        }

        private static string Base64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
    }

    public readonly record struct BuyerApiKeyMaterial(string Secret, string Prefix, string Hash);
}
