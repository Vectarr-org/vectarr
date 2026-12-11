namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Length check for questions and answers. Off-platform contact details are held for review, not masked.
    /// </summary>
    public static class PartConversationText
    {
        public const int MaxLength = 2000;
        public const int MaxPerHour = 30;
        public const string HiddenMarker = "hidden by moderator";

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

            text = trimmed;
            return true;
        }
    }
}
