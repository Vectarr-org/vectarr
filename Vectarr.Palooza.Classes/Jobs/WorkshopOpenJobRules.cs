using Vectarr.Palooza.CoreClasses.Enums;

namespace Vectarr.Palooza.Classes.Jobs
{
    /// <summary>
    /// A published job stays visible to shops after the first pending bid.
    /// It leaves the list when it is awarded, accepted, removed, manually priced, or no longer published.
    /// Job has no bidding deadline column.
    /// </summary>
    public static class WorkshopOpenJobRules
    {
        public static bool IsOpenForShops(
            JobStatusEnum status,
            bool isRemoved,
            bool manualPricing,
            int? winningBidId,
            bool hasAcceptedBid)
        {
            return status == JobStatusEnum.Published
                && !isRemoved
                && !manualPricing
                && winningBidId == null
                && !hasAcceptedBid;
        }
    }
}
