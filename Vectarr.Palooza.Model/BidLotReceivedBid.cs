using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// A quote received for one part. Supplier identity, unit cost, and markup are internal.
    /// Buyer responses are mapped without those columns.
    /// </summary>
    [Table("Quote.BidLotReceivedBids")]
    public class BidLotReceivedBid : BaseModel
    {
        public Guid PublicId { get; set; }
        public int BidLotPartId { get; set; }
        public virtual BidLotPart? BidLotPart { get; set; }
        public string Status { get; set; } = "received";
        public decimal? Amount { get; set; }
        public string? Currency { get; set; }
        /// <summary>Shop estimate of shipping. Display only. Not added to <see cref="Amount"/>.</summary>
        public decimal? EstimatedShipping { get; set; }
        public int? LeadDays { get; set; }
        public string? Notes { get; set; }
        public DateTime ReceivedAt { get; set; }
        public int? WorkshopId { get; set; }
        public string? SupplierName { get; set; }
        public decimal? UnitCost { get; set; }
        public decimal? MarkupPercent { get; set; }
        public string? InternalNotes { get; set; }
    }
}
