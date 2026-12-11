using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Vectarr.Palooza.Classes.Webhooks
{
    /// <summary>
    /// Stripe-style signature: t=&lt;unix seconds&gt;,v1=&lt;hex hmac-sha256 of "{t}.{body}"&gt;.
    /// </summary>
    public static class WebhookSigner
    {
        public const string HeaderName = "X-Vectarr-Signature";
        public static readonly TimeSpan DefaultTolerance = TimeSpan.FromMinutes(5);

        public static string Sign(string secret, long unixSeconds, string body)
        {
            var hex = Hex(secret, unixSeconds, body);
            return "t=" + unixSeconds.ToString(CultureInfo.InvariantCulture) + ",v1=" + hex;
        }

        public static bool Verify(string secret, string? signatureHeader, string body, DateTime utcNow, TimeSpan? tolerance = null)
        {
            if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signatureHeader))
            {
                return false;
            }

            long? timestamp = null;
            string? v1 = null;
            foreach (var part in signatureHeader.Split(','))
            {
                var piece = part.Trim();
                if (piece.StartsWith("t=", StringComparison.Ordinal))
                {
                    if (long.TryParse(piece[2..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                    {
                        timestamp = parsed;
                    }
                }
                else if (piece.StartsWith("v1=", StringComparison.Ordinal))
                {
                    v1 = piece[3..];
                }
            }

            if (timestamp == null || string.IsNullOrWhiteSpace(v1))
            {
                return false;
            }

            var skew = utcNow - DateTimeOffset.FromUnixTimeSeconds(timestamp.Value).UtcDateTime;
            if (skew.Duration() > (tolerance ?? DefaultTolerance))
            {
                return false;
            }

            var expected = Encoding.ASCII.GetBytes(Hex(secret, timestamp.Value, body));
            var actual = Encoding.ASCII.GetBytes(v1.Trim().ToLowerInvariant());
            return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
        }

        private static string Hex(string secret, long unixSeconds, string body)
        {
            var payload = Encoding.UTF8.GetBytes(unixSeconds.ToString(CultureInfo.InvariantCulture) + "." + body);
            var key = Encoding.UTF8.GetBytes(secret);
            var hash = HMACSHA256.HashData(key, payload);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}
