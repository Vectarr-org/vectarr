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
        public decimal Amount { get; set; }
        /// <summary>Copied from the bid for display. Not included in the order total.</summary>
        public decimal? EstimatedShipping { get; set; }
        public int LeadDays { get; set; }
        public virtual ICollection<BuyerProjectOrderLinePart> Parts { get; set; } = new List<BuyerProjectOrderLinePart>();
    }
}
