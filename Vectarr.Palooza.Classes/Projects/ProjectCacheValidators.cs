namespace Vectarr.Palooza.Classes.Projects
{
    /// <summary>
    /// Cheap "has anything changed" check for the public project page.
    /// Equal timestamps and a matching ETag both mean unchanged.
    /// </summary>
    public static class ProjectCacheValidators
    {
        public static string Version(int projectId, DateTime updatedAtUtc) =>
            projectId + "-" + UnixMilliseconds(updatedAtUtc);

        public static bool IsNotModified(string version, DateTime updatedAtUtc, string? ifNoneMatch, DateTimeOffset? updatedSince)
        {
            if (updatedSince.HasValue && UnixMilliseconds(updatedAtUtc) <= UnixMilliseconds(updatedSince.Value.UtcDateTime))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(ifNoneMatch))
            {
                return false;
            }

            var current = "\"" + version + "\"";
            foreach (var part in ifNoneMatch.Split(','))
            {
                var token = part.Trim();
                if (token.StartsWith("W/", StringComparison.OrdinalIgnoreCase))
                {
                    token = token[2..].Trim();
                }

                if (token == "*" || string.Equals(token, current, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public static long UnixMilliseconds(DateTime value)
        {
            var utc = value.Kind switch
            {
                DateTimeKind.Utc => value,
                DateTimeKind.Local => value.ToUniversalTime(),
                _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
            };
            return new DateTimeOffset(utc).ToUnixTimeMilliseconds();
        }
    }
}
