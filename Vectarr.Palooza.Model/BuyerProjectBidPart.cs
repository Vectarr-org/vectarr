using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>Parts a bid priced. Package bids list every part in the package at submit time.</summary>
    [Table("Quote.BuyerProjectBidParts")]
    public class BuyerProjectBidPart : BaseModel
    {
        public int BuyerProjectBidId { get; set; }
        public virtual BuyerProjectBid? Bid { get; set; }
        public int BidLotPartId { get; set; }
        public virtual BidLotPart? BidLotPart { get; set; }
    }
}
