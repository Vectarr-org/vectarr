using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.BidLotFiles")]
    public class BidLotFile : BaseModel
    {
        public Guid PublicId { get; set; }
        public int? BidLotId { get; set; }
        public virtual BidLot? BidLot { get; set; }
        public int? BidLotPartId { get; set; }
        public virtual BidLotPart? BidLotPart { get; set; }
        public string FileName { get; set; } = "";
        public string StoredFileName { get; set; } = "";
        public string? ContentType { get; set; }
        public long ByteSize { get; set; }
    }
}
