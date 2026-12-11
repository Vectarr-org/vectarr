using System.Text.RegularExpressions;

namespace Vectarr.Palooza.Classes.Projects
{
    /// <summary>
    /// Stops supplier contact details from being saved into text the customer page shows.
    /// File links are a separate field and are not checked here.
    /// </summary>
    public static class ProjectCustomerText
    {
        private static readonly Regex Email = new(
            @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex Url = new(
            @"((https?://|ftp://|www\.)[^\s]+)|(\b[a-z0-9][a-z0-9\-]*\.(com|net|org|io|co|in|us|uk|de|cn|info|biz)\b)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex PhoneCandidate = new(
            @"(?<!\d)(?:\+|00)?(?:[\s().\-]*\d){10,15}(?!\d)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static bool ContainsContact(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            if (Email.IsMatch(value) || Url.IsMatch(value))
            {
                return true;
            }

            foreach (Match match in PhoneCandidate.Matches(value))
            {
                if (LooksLikePhone(match.Value))
                {
                    return true;
                }
            }

            return false;
        }

        public static string RejectionMessage(string label) =>
            label + " can't include an email address, phone number, or web address.";

        /// <summary>
        /// Customer-visible copy. Contact details become null so they are not serialized.
        /// </summary>
        public static string? ForCustomer(string? value) => ContainsContact(value) ? null : value;

        private static bool LooksLikePhone(string candidate)
        {
            var digits = 0;
            var separated = false;
            foreach (var ch in candidate)
            {
                if (char.IsDigit(ch))
                {
                    digits++;
                }
                else if (ch is '+' or ' ' or '(' or ')' or '-' or '.')
                {
                    separated = true;
                }
            }

            return digits is >= 10 and <= 15 && (separated || candidate.Contains('+'));
        }
    }
}
