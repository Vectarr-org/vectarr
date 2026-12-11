using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// A shop price for a part, a lot, or a package. Amount is the price only.
    /// EstimatedShipping is a nullable display estimate and is never added to Amount.
    /// There is no markup column and no internal cost column on this table.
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
        public decimal Amount { get; set; }
        /// <summary>Nullable vendor shipping estimate. Display only. Not part of Amount.</summary>
        public decimal? EstimatedShipping { get; set; }
        public string Currency { get; set; } = "usd";
        public int LeadDays { get; set; }
        public string? Notes { get; set; }
        public string Status { get; set; } = "submitted";
        public DateTime SubmittedAt { get; set; }
        public virtual ICollection<BuyerProjectBidPart> CoveredParts { get; set; } = new List<BuyerProjectBidPart>();
        public virtual ICollection<BuyerProjectBidLotAmount> LotAmounts { get; set; } = new List<BuyerProjectBidLotAmount>();
    }
}
