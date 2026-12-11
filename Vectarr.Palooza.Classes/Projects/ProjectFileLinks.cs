namespace Vectarr.Palooza.Classes.Projects
{
    public static class ProjectFileLinks
    {
        public const int MaxUrlLength = 2000;
        public const int MaxLabelLength = 200;
        public const int MaxLinksPerLine = 20;

        public static bool TryNormalize(string? raw, out string url, out string? error)
        {
            url = "";
            if (string.IsNullOrWhiteSpace(raw))
            {
                error = "A file link is required.";
                return false;
            }

            var text = raw.Trim();
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                || !string.IsNullOrEmpty(uri.UserInfo))
            {
                error = "File links must be http or https URLs.";
                return false;
            }

            url = uri.AbsoluteUri;
            if (url.Length > MaxUrlLength)
            {
                error = "A file link is too long.";
                return false;
            }

            error = null;
            return true;
        }
    }
}
