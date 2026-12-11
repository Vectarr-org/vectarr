using System.Net;
using System.Net.Sockets;

namespace Vectarr.Palooza.Classes.Webhooks
{
    /// <summary>
    /// Blocks webhook URLs that point at the local machine, a private network, or link-local metadata.
    /// DNS answers are checked by the caller and passed in, so a public name cannot hide a private address.
    /// </summary>
    public static class WebhookUrlGuard
    {
        public static bool TryValidate(string? url, IReadOnlyList<IPAddress>? resolved, out Uri? uri, out string? error)
        {
            uri = null;
            error = null;
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed))
            {
                error = "Webhook URL must be an absolute http or https URL.";
                return false;
            }

            if (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
            {
                error = "Webhook URL must use http or https.";
                return false;
            }

            if (!string.IsNullOrEmpty(parsed.UserInfo))
            {
                error = "Webhook URL must not include a username or password.";
                return false;
            }

            var host = parsed.IdnHost;
            if (IsBlockedHost(host))
            {
                error = "Webhook URL must not point at a local or private host.";
                return false;
            }

            if (IPAddress.TryParse(host, out var literal))
            {
                if (IsBlockedAddress(literal))
                {
                    error = "Webhook URL must not point at a local or private address.";
                    return false;
                }

                uri = parsed;
                return true;
            }

            if (resolved == null || resolved.Count == 0)
            {
                error = "Webhook host did not resolve.";
                return false;
            }

            if (resolved.Any(IsBlockedAddress))
            {
                error = "Webhook host resolves to a local or private address.";
                return false;
            }

            uri = parsed;
            return true;
        }

        public static bool IsBlockedHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
            {
                return true;
            }

            var name = host.Trim().TrimEnd('.').ToLowerInvariant();
            return name is "localhost" or "0.0.0.0" or "metadata.google.internal" or "instance-data"
                || name.EndsWith(".localhost", StringComparison.Ordinal)
                || name.EndsWith(".local", StringComparison.Ordinal)
                || name.EndsWith(".internal", StringComparison.Ordinal);
        }

        public static bool IsBlockedAddress(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }

            if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            {
                return true;
            }

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                var bytes = address.GetAddressBytes();
                if (bytes[0] == 10 || bytes[0] == 127 || bytes[0] == 0)
                {
                    return true;
                }

                if (bytes[0] == 169 && bytes[1] == 254)
                {
                    return true;
                }

                if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                {
                    return true;
                }

                if (bytes[0] == 192 && bytes[1] == 168)
                {
                    return true;
                }

                if (bytes[0] >= 224)
                {
                    return true;
                }
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast)
                {
                    return true;
                }

                var bytes = address.GetAddressBytes();
                if ((bytes[0] & 0xfe) == 0xfc)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
