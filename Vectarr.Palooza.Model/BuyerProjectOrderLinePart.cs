using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.BuyerProjectOrderLineParts")]
    public class BuyerProjectOrderLinePart : BaseModel
    {
        public int BuyerProjectOrderLineId { get; set; }
        public virtual BuyerProjectOrderLine? Line { get; set; }
        public Guid PartPublicId { get; set; }
        public string PartNumber { get; set; } = "";
        public int Quantity { get; set; }
    }
}
