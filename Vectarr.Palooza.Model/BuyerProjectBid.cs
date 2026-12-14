using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// A shop price for a part, a lot, or a package.
    /// <see cref="Amount"/> is the price the shop submitted.
    /// <see cref="BuyerAmount"/> is the price buyers, orders, and webhooks show.
    /// <see cref="MarkupPercent"/> is the percent used to compute <see cref="BuyerAmount"/> and is not sent to buyers.
    /// EstimatedShipping is not part of either price. The order charges a quote at cost and treats null as not included.
    /// </summary>
    [Table("Quote.BuyerProjectBids")]
    public class BuyerProjectBid : BaseModel
    {
        public Guid PublicId { get; set; }
        public int BuyerProjectId { get; set; }
        public virtual BuyerProject? BuyerProject { get; set; }
        public int WorkshopId { get; set; }
        public virtual Workshop? Workshop { get; set; }
        public string Scope { get; set; } = "lot";
        public int? BidLotId { get; set; }
        public virtual BidLot? BidLot { get; set; }
        public int? BuyerProjectPackageId { get; set; }
        public virtual BuyerProjectPackage? Package { get; set; }
        /// <summary>Price the shop submitted. Shops read this. Buyers do not.</summary>
        public decimal Amount { get; set; }
        /// <summary>Percent applied when <see cref="BuyerAmount"/> was stored. Not sent to buyers.</summary>
        public decimal MarkupPercent { get; set; }
        /// <summary>Price shown to the buyer. Rounded to cents. Does not include estimated shipping.</summary>
        public decimal BuyerAmount { get; set; }
        /// <summary>Nullable vendor shipping estimate. Display only. Not part of either price.</summary>
        public decimal? EstimatedShipping { get; set; }
        public string? DeclineReason { get; set; }
        public DateTime? DeclinedAt { get; set; }
        public string Currency { get; set; } = "usd";
        public int LeadDays { get; set; }
        public string? Notes { get; set; }
        public string Status { get; set; } = "submitted";
        public DateTime SubmittedAt { get; set; }
        public virtual ICollection<BuyerProjectBidPart> CoveredParts { get; set; } = new List<BuyerProjectBidPart>();
        public virtual ICollection<BuyerProjectBidLotAmount> LotAmounts { get; set; } = new List<BuyerProjectBidLotAmount>();
    }
}
