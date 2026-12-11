using Vectarr.Palooza.CoreClasses.Enums;

namespace Vectarr.Palooza.Classes.Jobs
{
    /// <summary>
    /// A published job stays visible to shops after the first pending bid.
    /// It leaves the list when it is awarded, accepted, removed, manually priced, no longer published,
    /// or past its optional bid deadline.
    /// </summary>
    public static class WorkshopOpenJobRules
    {
        public static bool IsOpenForShops(
            JobStatusEnum status,
            bool isRemoved,
            bool manualPricing,
            int? winningBidId,
            bool hasAcceptedBid,
            DateTime? bidDeadlineUtc = null,
            DateTime? utcNow = null)
        {
            return status == JobStatusEnum.Published
                && !isRemoved
                && !manualPricing
                && winningBidId == null
                && !hasAcceptedBid
                && BidDeadline.IsOpen(bidDeadlineUtc, utcNow ?? DateTime.UtcNow);
        }
    }
}
