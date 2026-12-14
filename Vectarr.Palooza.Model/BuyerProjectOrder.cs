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
        public string Status { get; set; } = "awaitingPayment";
        public string PaymentStatus { get; set; } = "awaitingPayment";
        public string? PaymentMethod { get; set; }
        public string? PaymentReference { get; set; }
        public decimal? PaymentAmount { get; set; }
        public int? PaidByIdentityId { get; set; }
        public DateTime? PaidAt { get; set; }
        /// <summary>Set when the shop start notice is sent. A later mark-paid does not send it again.</summary>
        public DateTime? StartNoticeSentAt { get; set; }
        public string ChargeStatus { get; set; } = "notCharged";
        public string ChargeMessage { get; set; } = "";
        public string Currency { get; set; } = "usd";
        /// <summary>Buyer prices plus each line's quoted shipping at cost. A missing quote adds nothing.</summary>
        public decimal AmountDue { get; set; }
        public decimal Total { get; set; }
        public string? StripeInvoiceId { get; set; }
        public string? StripeInvoiceStatus { get; set; }
        public string? HostedInvoiceUrl { get; set; }
        public string? PaymentFailureNote { get; set; }
        public virtual ICollection<BuyerProjectOrderLine> Lines { get; set; } = new List<BuyerProjectOrderLine>();
    }
}
