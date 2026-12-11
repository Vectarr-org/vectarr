using System.Text.RegularExpressions;

namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Keeps part questions and answers on the platform: length cap, and emails, phones, and URLs are masked.
    /// A short profanity list is masked the same way. This is not a complete filter.
    /// </summary>
    public static class PartConversationText
    {
        public const int MaxLength = 2000;
        public const int MaxPerHour = 30;
        public const string HiddenMarker = "hidden by moderator";

        private static readonly Regex Email = new(@"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Url = new(@"\b(?:https?://|www\.)\S+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Phone = new(@"(?:\+?\d[\d\s().\-]{6,}\d)", RegexOptions.Compiled);
        private static readonly string[] Profanity = ["damn", "hell", "crap", "shit", "fuck"];

        public static bool TryPrepare(string? raw, out string text, out string? error)
        {
            text = "";
            error = null;
            if (string.IsNullOrWhiteSpace(raw))
            {
                error = "A question or answer is required.";
                return false;
            }

            var trimmed = raw.Trim();
            if (trimmed.Length > MaxLength)
            {
                error = "Questions and answers must be 2000 characters or fewer.";
                return false;
            }

            text = Mask(trimmed);
            return true;
        }

        public static string Mask(string value)
        {
            var masked = Email.Replace(value, "[removed]");
            masked = Url.Replace(masked, "[removed]");
            masked = Phone.Replace(masked, match => DigitCount(match.Value) >= 7 ? "[removed]" : match.Value);
            foreach (var word in Profanity)
            {
                masked = Regex.Replace(masked, @"\b" + Regex.Escape(word) + @"\b", new string('*', word.Length), RegexOptions.IgnoreCase);
            }

            return masked;
        }

        private static int DigitCount(string value)
        {
            var count = 0;
            foreach (var ch in value)
            {
                if (char.IsDigit(ch))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
