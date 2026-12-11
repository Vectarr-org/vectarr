using System.Globalization;

namespace Vectarr.Palooza.Classes.Jobs
{
    public static class BidDeadline
    {
        /// <summary>
        /// A date-only value means the end of that UTC day, so the item stays open through the date.
        /// A date-time is converted to UTC.
        /// </summary>
        public static bool TryParse(string? text, out DateTime? utc, out string? error)
        {
            utc = null;
            error = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }

            var trimmed = text.Trim();
            if (DateTime.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                utc = new DateTime(date.Year, date.Month, date.Day, 23, 59, 59, DateTimeKind.Utc);
                return true;
            }

            if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var instant))
            {
                utc = instant.UtcDateTime;
                return true;
            }

            error = "bidDeadline must be an ISO date (YYYY-MM-DD) or an ISO date-time.";
            return false;
        }

        public static bool IsOpen(DateTime? deadlineUtc, DateTime utcNow)
        {
            return deadlineUtc == null || deadlineUtc.Value > utcNow;
        }
    }
}
