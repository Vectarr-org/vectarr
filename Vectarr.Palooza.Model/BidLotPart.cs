using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.BidLotParts")]
    public class BidLotPart : BaseModel
    {
        public Guid PublicId { get; set; }
        public int BidLotId { get; set; }
        public virtual BidLot? BidLot { get; set; }
        public string? ClientReference { get; set; }
        public string PartNumber { get; set; } = "";
        public string? PartName { get; set; }
        public string? Description { get; set; }
        public int Quantity { get; set; }
        public string? Material { get; set; }
        public string? Process { get; set; }
        public string? ProcessDetail { get; set; }
        public string? ThicknessMm { get; set; }
        public string? SizeMm { get; set; }
        public string? Hands { get; set; }
        public string? FinishCode { get; set; }
        public string? FinishText { get; set; }
        public string? FinishLotId { get; set; }
        public int? QtyPerCart { get; set; }
        public string? Requirements { get; set; }
        public string? Notes { get; set; }
        public string Status { get; set; } = "open";
        public string ReviewStatus { get; set; } = "published";
        public string? City { get; set; }
        public string? State { get; set; }
        public string? PostalCode { get; set; }
        public string? Country { get; set; }
        public int SortOrder { get; set; }
        public DateTime? BidDeadlineUtc { get; set; }
        public virtual ICollection<BidLotFile> Files { get; set; } = new List<BidLotFile>();
        public virtual ICollection<BidLotReceivedBid> Bids { get; set; } = new List<BidLotReceivedBid>();
    }
}
