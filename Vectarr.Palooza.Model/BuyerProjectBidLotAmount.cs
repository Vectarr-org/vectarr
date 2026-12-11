using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>Optional per-lot split of a package price. Present only when the shop sent a breakdown that sums to the package amount.</summary>
    [Table("Quote.BuyerProjectBidLotAmounts")]
    public class BuyerProjectBidLotAmount : BaseModel
    {
        public int BuyerProjectBidId { get; set; }
        public virtual BuyerProjectBid? Bid { get; set; }
        public int BidLotId { get; set; }
        public virtual BidLot? BidLot { get; set; }
        /// <summary>Shop price for this lot. The package breakdown must sum to the shop package price.</summary>
        public decimal Amount { get; set; }
        /// <summary>Buyer price for this lot, rounded to cents on its own.</summary>
        public decimal BuyerAmount { get; set; }
    }
}
