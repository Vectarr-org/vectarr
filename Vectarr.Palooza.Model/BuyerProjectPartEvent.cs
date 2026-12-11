using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.BuyerProjectPartEvents")]
    public class BuyerProjectPartEvent : BaseModel
    {
        public int BuyerProjectId { get; set; }
        public virtual BuyerProject? BuyerProject { get; set; }
        public int BidLotPartId { get; set; }
        public virtual BidLotPart? BidLotPart { get; set; }
        public string Status { get; set; } = "";
        public DateTime At { get; set; }
    }
}
