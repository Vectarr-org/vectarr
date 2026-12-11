using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>A Stripe webhook event id that has already been applied. A second delivery is a no-op.</summary>
    [Table("Quote.ProcessedStripeEvents")]
    public class ProcessedStripeEvent : BaseModel
    {
        public string EventId { get; set; } = "";
        public string EventType { get; set; } = "";
    }
}
