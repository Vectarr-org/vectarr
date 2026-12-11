using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.BidLots")]
    public class BidLot : BaseModel
    {
        public Guid PublicId { get; set; }
        public int OwnerIdentityId { get; set; }
        public virtual Identity? Owner { get; set; }
        public string ReferenceNumber { get; set; } = "";
        public string? ClientReference { get; set; }
        public string Name { get; set; } = "";
        public string Status { get; set; } = "open";
        public string? Notes { get; set; }
        public string? Kind { get; set; }
        public string? Process { get; set; }
        public string? Folder { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public string? PostalCode { get; set; }
        public string? Country { get; set; }
        public string? ManifestHash { get; set; }
        /// <summary>Null until a Vectarr admin publishes the lot. The public library only lists published lots.</summary>
        public DateTime? PublishedAt { get; set; }
        public DateTime? BidDeadlineUtc { get; set; }
        public DateTime? DeadlineNotifiedAt { get; set; }
        /// <summary>published, underReview, or removed. Held text is not on the public list.</summary>
        public string ReviewStatus { get; set; } = "published";
        public virtual ICollection<BidLotPart> Parts { get; set; } = new List<BidLotPart>();
        public virtual ICollection<BidLotFile> ReferenceFiles { get; set; } = new List<BidLotFile>();
    }
}
