using Vectarr.Palooza.Classes.BaseApi;
using Vectarr.Palooza.CoreClasses.Enums;

namespace Vectarr.Palooza.Classes.Api
{
    public class BidModel : BaseApiModel
    {
        public JobModel Job { get; set; }
        public WorkshopModel Workshop { get; set; }
        public decimal Amount { get; set; }
        /// <summary>Stored shipping amount. Charging still reads this column. API clients should use <see cref="EstimatedShipping"/>.</summary>
        public decimal Shipping { get; set; }
        /// <summary>Estimated shipping, the same stored value as <see cref="Shipping"/>. Display only. Not added to <see cref="Amount"/>.</summary>
        public decimal? EstimatedShipping { get; set; }
        public decimal? Taxes { get; set; }
        public decimal? Tarrifs { get; set; }
        public string? Notes { get; set; }
        public BidStatusEnum Status { get; set; }
        public int? EstimatedDaysToComplete { get; set; }
        /// <summary>Same value as <see cref="EstimatedDaysToComplete"/>.</summary>
        public int? LeadTimeDays { get; set; }
    }
}
