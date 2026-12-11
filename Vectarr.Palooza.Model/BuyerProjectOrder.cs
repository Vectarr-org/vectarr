using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// A project order built from awarded bid amounts. Creating one does not charge a card.
    /// The charge step records that no provider is connected.
    /// </summary>
    [Table("Quote.BuyerProjectOrders")]
    public class BuyerProjectOrder : BaseModel
    {
        public Guid PublicId { get; set; }
        public int BuyerProjectId { get; set; }
        public virtual BuyerProject? BuyerProject { get; set; }
        public string Status { get; set; } = "paymentPending";
        public string ChargeStatus { get; set; } = "notCharged";
        public string ChargeMessage { get; set; } = "";
        public string Currency { get; set; } = "usd";
        public decimal Total { get; set; }
        public virtual ICollection<BuyerProjectOrderLine> Lines { get; set; } = new List<BuyerProjectOrderLine>();
    }
}
