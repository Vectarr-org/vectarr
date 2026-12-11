using System.Text.RegularExpressions;

namespace Vectarr.Palooza.Classes.BidLots
{
    public sealed class ContactMatch
    {
        public string Pattern { get; init; } = "";
        public int Start { get; init; }
        public int Length { get; init; }
    }

    /// <summary>
    /// Finds off-platform contact details in public text. Patterns are a list in this class so they can be reviewed and tested.
    /// Part numbers, dimensions, thread specs, and ISO/IS standard numbers are ignored.
    /// </summary>
    public static class OffPlatformContactDetector
    {
        private static readonly (string Name, Regex Pattern)[] Patterns =
        [
            ("email", new Regex(@"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
            ("emailObfuscated", new Regex(@"\b[A-Z0-9._%+\-]+\s+at\s+[A-Z0-9.\-]+\s+dot\s+[A-Z]{2,}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
            ("url", new Regex(@"\b(?:https?://|www\.)\S+", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
            ("domain", new Regex(@"\b(?:[a-z0-9-]+\.)+(?:com|net|org|io|co|in|app|me)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
            ("phone", new Regex(@"(?:\+\s*\d{1,3}[\s.\-]*)?(?:\(\d{3}\)|\d{3})[\s.\-]+\d{3}[\s.\-]+\d{4}\b", RegexOptions.Compiled)),
            ("phone", new Regex(@"\+\s*91[\s.\-]*[6-9]\d{9}\b", RegexOptions.Compiled)),
            ("phone", new Regex(@"\+\s*91[\s.\-]*[6-9]\d{4}[\s.\-]*\d{5}\b", RegexOptions.Compiled)),
            ("phoneObfuscated", new Regex(@"(?<!\d)(?:\d[\s.\-]){9,14}\d(?!\d)", RegexOptions.Compiled)),
            ("phoneObfuscated", new Regex(@"\b(?:zero|one|two|three|four|five|six|seven|eight|nine)(?:\s+(?:zero|one|two|three|four|five|six|seven|eight|nine)){9,}\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
            ("social", new Regex(@"\b(?:whatsapp|telegram|wechat|weixin|instagram|linkedin|skype)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
            ("handle", new Regex(@"(?<![A-Z0-9._%+\-])@[A-Z][A-Z0-9_]{2,}", RegexOptions.IgnoreCase | RegexOptions.Compiled)),
            ("contactPhrase", new Regex(@"\b(?:call|text|whatsapp|ping|dm)\s+me\b|\breach\s+me\s+at\b|\bcontact\s+me\s+(?:at|on)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled))
        ];

        private static readonly Regex[] Safe =
        [
            new Regex(@"\b[A-Z]{1,6}-\d{2,6}\b", RegexOptions.Compiled),
            new Regex(@"\bM\d+(?:\.\d+)?\s*[xX×]\s*\d+(?:\.\d+)?\b", RegexOptions.Compiled),
            new Regex(@"\bIS(?:O)?\s*-?\s*\d{3,5}(?:-\d+)?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
            new Regex(@"\d+(?:\.\d+)?\s*[xX×]\s*\d+(?:\.\d+)?(?:\s*(?:mm|cm|in|inch|inches))?", RegexOptions.IgnoreCase | RegexOptions.Compiled),
            new Regex(@"\d+(?:\.\d+)?\s*(?:mm|cm)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
            new Regex(@"(?:±|\+/-)\s*\d+(?:\.\d+)?", RegexOptions.Compiled)
        ];

        public static IReadOnlyList<ContactMatch> Scan(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return [];
            }

            var safe = Safe.SelectMany(pattern => pattern.Matches(text).Select(match => (match.Index, match.Length))).ToList();
            var found = new List<ContactMatch>();
            foreach (var (name, pattern) in Patterns)
            {
                foreach (Match match in pattern.Matches(text))
                {
                    if (safe.Any(span => Overlaps(span.Index, span.Length, match.Index, match.Length)))
                    {
                        continue;
                    }

                    if ((name == "phone" || name == "phoneObfuscated") && name == "phone" && DigitCount(match.Value) < 10)
                    {
                        continue;
                    }

                    if (found.Any(existing => Overlaps(existing.Start, existing.Length, match.Index, match.Length)))
                    {
                        continue;
                    }

                    found.Add(new ContactMatch { Pattern = name, Start = match.Index, Length = match.Length });
                }
            }

            return found;
        }

        public static string Snippet(string text, IReadOnlyList<ContactMatch> matches)
        {
            if (matches.Count == 0 || string.IsNullOrEmpty(text))
            {
                return "";
            }

            var first = matches[0];
            var start = Math.Max(0, first.Start - 24);
            var end = Math.Min(text.Length, first.Start + first.Length + 24);
            return text[start..end].Replace('\n', ' ').Trim();
        }

        private static bool Overlaps(int start, int length, int otherStart, int otherLength)
        {
            return start < otherStart + otherLength && otherStart < start + length;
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

    public static class OffPlatformContactPolicy
    {
        public const string BannedCode = "account_banned";
        public const string UnderReviewCode = "content_under_review";
        public const string UnderReview = "underReview";
        public const string Published = "published";
        public const string Removed = "removed";

        public const string PolicyText =
            "Do not put off-platform contact information in uploads, questions, answers, or messages. "
            + "That includes phone numbers, email addresses, links, and messaging handles such as WhatsApp, Telegram, WeChat, Instagram, LinkedIn, or Skype. "
            + "Matching content is held for review and is not shown publicly. The author sees it as under review. "
            + "Repeat or deliberate attempts can lead to a ban of the account and its API keys.";

        public const string BannedMessage =
            "This account is banned and cannot create listings, ask or answer questions, bid, or send messages.";
    }

    public sealed class ContactPolicyResponse
    {
        public string Policy { get; set; } = OffPlatformContactPolicy.PolicyText;
        public Dictionary<string, string> ErrorCodes { get; set; } = [];
    }
}
