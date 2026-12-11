using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// Buyer webhook. The signing secret is stored so deliveries can be signed. It is not returned on list.
    /// </summary>
    [Table("Identity.BuyerWebhooks")]
    public class BuyerWebhook : BaseModel
    {
        public Guid PublicId { get; set; }
        public int OwnerIdentityId { get; set; }
        public int? BuyerApiKeyId { get; set; }
        public string Url { get; set; } = "";
        public string SigningSecret { get; set; } = "";
        public virtual ICollection<BuyerWebhookDelivery> Deliveries { get; set; } = new List<BuyerWebhookDelivery>();
    }

    [Table("Identity.BuyerWebhookDeliveries")]
    public class BuyerWebhookDelivery : BaseModel
    {
        public int BuyerWebhookId { get; set; }
        public virtual BuyerWebhook? Webhook { get; set; }
        public string EventType { get; set; } = "";
        public string PayloadJson { get; set; } = "";
        public string State { get; set; } = "pending";
        public int AttemptCount { get; set; }
        public DateTime NextAttemptAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public int? LastStatusCode { get; set; }
        public string? LastError { get; set; }
    }
}
