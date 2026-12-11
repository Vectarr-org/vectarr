using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// A buyer's whole product. Lots and parts stay on bid lots; this row groups them
    /// so the buyer can split bidding and/or offer a package bid.
    /// </summary>
    [Table("Quote.BuyerProjects")]
    public class BuyerProject : BaseModel
    {
        public Guid PublicId { get; set; }
        public int OwnerIdentityId { get; set; }
        public virtual Identity? Owner { get; set; }
        public string ReferenceNumber { get; set; } = "";
        public string? ClientReference { get; set; }
        public string Name { get; set; } = "";
        public string? Notes { get; set; }
        public string Currency { get; set; } = "usd";
        public bool AllowSplitBidding { get; set; } = true;
        public bool OfferWholePackage { get; set; }
        /// <summary>Null until a Vectarr admin publishes the project. Shops only see published projects.</summary>
        public DateTime? PublishedAt { get; set; }
        /// <summary>Customer-facing rollup. Recomputed when parts, bids, or awards change.</summary>
        public string Status { get; set; } = "draft";
        public virtual ICollection<BuyerProjectLot> Lots { get; set; } = new List<BuyerProjectLot>();
        public virtual ICollection<BuyerProjectPackage> Packages { get; set; } = new List<BuyerProjectPackage>();
        public virtual ICollection<BuyerProjectBid> Bids { get; set; } = new List<BuyerProjectBid>();
        public virtual ICollection<BuyerProjectAward> Awards { get; set; } = new List<BuyerProjectAward>();
        public virtual ICollection<BuyerProjectPartState> PartStates { get; set; } = new List<BuyerProjectPartState>();
        public virtual ICollection<BuyerProjectPartEvent> PartEvents { get; set; } = new List<BuyerProjectPartEvent>();
        public virtual ICollection<BuyerProjectOrder> Orders { get; set; } = new List<BuyerProjectOrder>();
    }
}
