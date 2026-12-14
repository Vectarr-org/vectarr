using System.Globalization;

namespace Vectarr.Palooza.Classes.BidLots
{
    public static class BidLotEtag
    {
        public static string Format(Guid publicId, DateTime updatedAtUtc)
        {
            var utc = DateTime.SpecifyKind(updatedAtUtc, DateTimeKind.Utc);
            var ms = new DateTimeOffset(utc).ToUnixTimeMilliseconds();
            return "W/\"" + publicId.ToString("N") + "-" + ms.ToString(CultureInfo.InvariantCulture) + "\"";
        }

        public static string FormatList(DateTime? newestUtc)
        {
            if (newestUtc == null)
            {
                return "W/\"empty\"";
            }

            var utc = DateTime.SpecifyKind(newestUtc.Value, DateTimeKind.Utc);
            var ms = new DateTimeOffset(utc).ToUnixTimeMilliseconds();
            return "W/\"list-" + ms.ToString(CultureInfo.InvariantCulture) + "\"";
        }

        /// <summary>
        /// For a list that a row can leave without the newest time changing, such as a lot moved to another account.
        /// </summary>
        public static string FormatList(DateTime? newestUtc, int count)
        {
            var etag = FormatList(newestUtc);
            return newestUtc == null ? etag : etag[..^1] + "-" + count.ToString(CultureInfo.InvariantCulture) + "\"";
        }

        /// <summary>
        /// 304 when If-None-Match names this representation, or when updatedSince is at or after the resource time.
        /// </summary>
        public static bool IsNotModified(string? ifNoneMatch, string etag, DateTime? updatedSince, DateTime updatedAtUtc)
        {
            if (!string.IsNullOrWhiteSpace(ifNoneMatch) && Matches(ifNoneMatch, etag))
            {
                return true;
            }

            if (updatedSince.HasValue)
            {
                var since = updatedSince.Value.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(updatedSince.Value, DateTimeKind.Utc)
                    : updatedSince.Value.ToUniversalTime();
                var updated = updatedAtUtc.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(updatedAtUtc, DateTimeKind.Utc)
                    : updatedAtUtc.ToUniversalTime();
                if (updated <= since)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool Matches(string ifNoneMatch, string etag)
        {
            foreach (var candidate in ifNoneMatch.Split(','))
            {
                var token = candidate.Trim();
                if (token.StartsWith("W/", StringComparison.OrdinalIgnoreCase))
                {
                    token = token[2..].Trim();
                }

                var expected = etag.StartsWith("W/", StringComparison.OrdinalIgnoreCase) ? etag[2..] : etag;
                if (string.Equals(token.Trim(), expected.Trim(), StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
