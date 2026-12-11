using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    [Table("Quote.BuyerProjectAwards")]
    public class BuyerProjectAward : BaseModel
    {
        public Guid PublicId { get; set; }
        public int BuyerProjectId { get; set; }
        public virtual BuyerProject? BuyerProject { get; set; }
        public int BuyerProjectBidId { get; set; }
        public virtual BuyerProjectBid? Bid { get; set; }
        public int AwardedByIdentityId { get; set; }
        public bool OnBehalfOfBuyer { get; set; }
        public DateTime AwardedAt { get; set; }
    }
}
