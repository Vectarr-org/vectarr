using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Serialization;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.Classes.BaseApi;
using Vectarr.Palooza.CoreClasses.Wrappers;

namespace Vectarr.Palooza.Classes.Api
{
    public class JobModel : BaseApiModel
    {
        public ToleranceEnum? Tolerance { get; set; }
        public string? ToleranceText => Tolerance.HasValue  ? new ToleranceEnumWrapper().GetDisplayText(Tolerance.Value) : null;
        public SourceFinishEnum? SourceFinish { get; set; }
        public string? SourceFinishText => SourceFinish.HasValue ? new SourceFinishEnumWrapper().GetDisplayText(SourceFinish.Value) : null;
        public string? AdditionalNotes { get; set; }
        public ManufacturingTypeEnum? ManufacturingType { get; set; }
        public string? ManufacturingTypeText => ManufacturingType.HasValue ? new ManufacturingTypeEnumWrapper().GetDisplayText(ManufacturingType.Value) : null;
        public MaterialEnum? Material { get; set; }
        public string? MaterialText => Material.HasValue ? new MaterialEnumWrapper().GetDisplayText(Material.Value) : null;
        public List<ImageModel> Files { get; set; }
        public List<JobQualityCheckRequestModel> QualityChecks { get; set; }
        public CostVsSpeedEnum CostVsSpeed { get; set; }
        public string CostVsSpeedText => new CostVsSpeedEnumWrapper().GetDisplayText(CostVsSpeed);
        public string CostVsSpeedDescription => new CostVsSpeedEnumWrapper().GetDisplayDescription(CostVsSpeed);
        public int Quantity { get; set; }
        public JobStatusEnum Status { get; set; }
        public string StatusText => new JobStatusEnumWrapper().GetDisplayText(Status);
        public DateTime? PublishDate { get; set; }
        public List<BidModel>? Bids { get; set; }
        public decimal? InitialPrice { get; set; }
        public bool ManualPricing { get; set; }
        public CreatorModel? Creator { get; set; }
        public string? Title { get; set; }
        public string? Description { get; set; }
        public int? WorkOrderId { get; set; }

        /// <summary>
        /// Workshop that won this job, when a work order exists. Used to decide who may see
        /// the buyer's exact ship-to. Not part of the API payload.
        /// </summary>
        [JsonIgnore]
        public int? AwardedWorkshopId { get; set; }
        public int? QCPercentage { get; set; }
        public bool RequireQcConfirmation { get; set; }
        public bool AutoAcceptQcReport { get; set; }

        public string? ShipToCity { get; set; }
        public string? ShipToState { get; set; }
        public string? ShipToPostalCode { get; set; }
        public string? ShipToCountry { get; set; }
        public DateTime? BidDeadlineUtc { get; set; }
    }
}
