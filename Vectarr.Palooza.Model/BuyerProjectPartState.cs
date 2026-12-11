using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>Customer-facing flags that do not belong on the bid-lot part row.</summary>
    [Table("Quote.BuyerProjectPartStates")]
    public class BuyerProjectPartState : BaseModel
    {
        public int BuyerProjectId { get; set; }
        public virtual BuyerProject? BuyerProject { get; set; }
        public int BidLotPartId { get; set; }
        public virtual BidLotPart? BidLotPart { get; set; }
        public bool QuestionsOpen { get; set; }
        /// <summary>inProduction, shipped, or delivered after award. Null until then.</summary>
        public string? ProgressStatus { get; set; }
        /// <summary>Last customer status written to the timeline.</summary>
        public string? CustomerStatus { get; set; }
    }
}
