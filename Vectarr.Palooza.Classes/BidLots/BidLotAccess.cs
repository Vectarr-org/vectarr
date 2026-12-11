namespace Vectarr.Palooza.Classes.BidLots
{
    public static class BidLotAccess
    {
        public static bool CanRead(int ownerIdentityId, int callerIdentityId)
        {
            return ownerIdentityId > 0 && ownerIdentityId == callerIdentityId;
        }
    }

    public static class IdempotencyRules
    {
        public const string HeaderName = "Idempotency-Key";

        public enum Decision
        {
            Proceed,
            Replay,
            Conflict
        }

        public static bool TryNormalizeKey(string? key, out string? normalized, out string? error)
        {
            normalized = null;
            error = null;
            if (string.IsNullOrWhiteSpace(key))
            {
                return true;
            }

            var trimmed = key.Trim();
            if (trimmed.Length > BidLotLimits.MaxIdempotencyKeyLength)
            {
                error = "Idempotency-Key must be 200 characters or fewer.";
                return false;
            }

            foreach (var ch in trimmed)
            {
                if (ch < 0x21 || ch > 0x7e)
                {
                    error = "Idempotency-Key must be printable ASCII without spaces.";
                    return false;
                }
            }

            normalized = trimmed;
            return true;
        }

        public static Decision Decide(string? storedHash, string requestHash)
        {
            if (string.IsNullOrEmpty(storedHash))
            {
                return Decision.Proceed;
            }

            return string.Equals(storedHash, requestHash, StringComparison.Ordinal)
                ? Decision.Replay
                : Decision.Conflict;
        }
    }
}
