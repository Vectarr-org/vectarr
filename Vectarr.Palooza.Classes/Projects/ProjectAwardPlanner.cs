namespace Vectarr.Palooza.Classes.Projects
{
    public sealed class AwardBidSnapshot
    {
        public string Id { get; set; } = "";
        public string Status { get; set; } = "";
        public List<string> PartIds { get; set; } = [];
    }

    public sealed class AwardDecision
    {
        public bool Ok { get; set; }
        public string? Error { get; set; }
        public List<string> CloseBidIds { get; set; } = [];
        public List<string> AwardPartIds { get; set; } = [];
    }

    /// <summary>
    /// Awarding a bid closes every other submitted bid that covers any of the same parts.
    /// A package bid and a per-lot bid conflict when their parts overlap. A bid on a different lot stays open.
    /// </summary>
    public static class ProjectAwardPlanner
    {
        public static AwardDecision Decide(string bidId, IReadOnlyList<AwardBidSnapshot> bids, IReadOnlySet<string> alreadyAwardedPartIds)
        {
            var bid = bids.FirstOrDefault(row => string.Equals(row.Id, bidId, StringComparison.Ordinal));
            if (bid == null)
            {
                return Fail("Bid was not found.");
            }

            if (string.Equals(bid.Status, BuyerProjectBidStatuses.Declined, StringComparison.Ordinal))
            {
                return Fail("A declined bid cannot be awarded.");
            }

            if (!string.Equals(bid.Status, BuyerProjectBidStatuses.Submitted, StringComparison.Ordinal))
            {
                return Fail("Only a submitted bid can be awarded.");
            }

            var parts = bid.PartIds.Distinct(StringComparer.Ordinal).ToList();
            if (parts.Count == 0)
            {
                return Fail("The bid does not cover any parts.");
            }

            if (parts.Any(alreadyAwardedPartIds.Contains))
            {
                return Fail("A package or lot award already covers one of these parts.");
            }

            var close = bids
                .Where(other => !string.Equals(other.Id, bid.Id, StringComparison.Ordinal))
                .Where(other => string.Equals(other.Status, BuyerProjectBidStatuses.Submitted, StringComparison.Ordinal))
                .Where(other => other.PartIds.Any(partId => parts.Contains(partId, StringComparer.Ordinal)))
                .Select(other => other.Id)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();

            return new AwardDecision
            {
                Ok = true,
                CloseBidIds = close,
                AwardPartIds = parts.OrderBy(id => id, StringComparer.Ordinal).ToList()
            };
        }

        private static AwardDecision Fail(string error)
        {
            return new AwardDecision { Ok = false, Error = error };
        }
    }
}
