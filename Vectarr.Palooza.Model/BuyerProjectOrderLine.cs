using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.BuyerProjectOrderLines")]
    public class BuyerProjectOrderLine : BaseModel
    {
        public int BuyerProjectOrderId { get; set; }
        public virtual BuyerProjectOrder? Order { get; set; }
        public int BuyerProjectBidId { get; set; }
        public Guid BidPublicId { get; set; }
        public string Scope { get; set; } = "";
        public string SupplierLabel { get; set; } = "";
        public string? SupplierName { get; set; }
        public string? SupplierCity { get; set; }
        public string? SupplierState { get; set; }
        /// <summary>Price the shop submitted. Not shown to the buyer.</summary>
        public decimal ShopAmount { get; set; }
        /// <summary>Percent stored when the buyer price was computed. Not shown to the buyer.</summary>
        public decimal MarkupPercent { get; set; }
        /// <summary>Buyer price for this line. Estimated shipping is not included in this field.</summary>
        public decimal BuyerAmount { get; set; }
        /// <summary>Same value as <see cref="BuyerAmount"/>. Buyer responses read this.</summary>
        public decimal Amount { get; set; }
        /// <summary>Quoted shipping, charged at cost on the order and never marked up. Null means not included.</summary>
        public decimal? EstimatedShipping { get; set; }
        public int LeadDays { get; set; }
        public virtual ICollection<BuyerProjectOrderLinePart> Parts { get; set; } = new List<BuyerProjectOrderLinePart>();
    }
}
