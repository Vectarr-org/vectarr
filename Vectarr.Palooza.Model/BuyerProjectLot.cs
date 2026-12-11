using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>Membership of an existing bid lot in a buyer project. The lot row itself is unchanged.</summary>
    [Table("Quote.BuyerProjectLots")]
    public class BuyerProjectLot : BaseModel
    {
        public int BuyerProjectId { get; set; }
        public virtual BuyerProject? BuyerProject { get; set; }
        public int BidLotId { get; set; }
        public virtual BidLot? BidLot { get; set; }
        public int SortOrder { get; set; }
        /// <summary>When false, shops cannot bid this lot or its parts. Package bids can still include it.</summary>
        public bool SplitBidding { get; set; } = true;
    }
}
