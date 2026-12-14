using Vectarr.Palooza.Classes.BidLots;

namespace Vectarr.Palooza.Classes.Projects
{
    public sealed class AwardedSupplierModel
    {
        public string Name { get; set; } = "";
        public string? City { get; set; }
        public string? State { get; set; }
    }

    public sealed class BuyerProjectTimelineEntry
    {
        public string Status { get; set; } = "";
        public DateTime At { get; set; }
    }

    public sealed class BuyerProjectPartModel
    {
        public Guid Id { get; set; }
        public Guid LotId { get; set; }
        public string PartNumber { get; set; } = "";
        public string? PartName { get; set; }
        public string? Description { get; set; }
        public int Quantity { get; set; }
        public string? Material { get; set; }
        public string? Process { get; set; }
        public string Status { get; set; } = ProjectCustomerStatus.Draft;
        public bool QuestionsOpen { get; set; }
        public string? ProgressStatus { get; set; }
        public BidLotShipTo? ShipTo { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<BuyerProjectTimelineEntry> Timeline { get; set; } = [];
    }

    public sealed class BuyerProjectBidModel
    {
        public Guid Id { get; set; }
        public string Scope { get; set; } = "";
        public Guid? LotId { get; set; }
        public Guid? PackageId { get; set; }
        public string Status { get; set; } = "";
        public string SupplierLabel { get; set; } = "";
        public AwardedSupplierModel? AwardedSupplier { get; set; }
        public decimal Amount { get; set; }
        public decimal? EstimatedShipping { get; set; }
        public string Currency { get; set; } = "";
        public int LeadDays { get; set; }
        /// <summary>Same number as <see cref="LeadDays"/>. Matches the bid-lot field name.</summary>
        public int LeadTimeDays
        {
            get => LeadDays;
            set => LeadDays = value;
        }
        public string? Notes { get; set; }
        public string? DeclineReason { get; set; }
        public DateTime SubmittedAt { get; set; }
        public DateTime? AwardedAt { get; set; }
        public List<Guid> CoveredPartIds { get; set; } = [];
        public List<BuyerProjectLotAmountModel> LotBreakdown { get; set; } = [];
    }

    public sealed class BuyerProjectLotAmountModel
    {
        public Guid LotId { get; set; }
        public decimal Amount { get; set; }
    }

    public sealed class BuyerProjectLotModel
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string? Process { get; set; }
        public string? Kind { get; set; }
        public string BidLotStatus { get; set; } = "";
        public bool SplitBidding { get; set; }
        public string Status { get; set; } = ProjectCustomerStatus.Draft;
        public List<ProjectStatusCount> StatusCounts { get; set; } = [];
        public BidLotShipTo? ShipTo { get; set; }
        public int SortOrder { get; set; }
        public List<BuyerProjectPartModel> Parts { get; set; } = [];
    }

    public sealed class BuyerProjectPackageModel
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "";
        public List<Guid> LotIds { get; set; } = [];
    }

    public sealed class BuyerProjectDetail
    {
        public Guid Id { get; set; }
        public string ReferenceNumber { get; set; } = "";
        public string? ClientReference { get; set; }
        public string Name { get; set; } = "";
        public string? Notes { get; set; }
        public string Currency { get; set; } = "usd";
        public string Status { get; set; } = ProjectCustomerStatus.Draft;
        public List<ProjectStatusCount> StatusCounts { get; set; } = [];
        public bool AllowSplitBidding { get; set; }
        public bool OfferWholePackage { get; set; }
        /// <summary>Whether POST /api/projects/{id}/orders is available. Read this instead of calling the order route.</summary>
        public bool ProjectOrdersEnabled { get; set; }
        public string? PaymentStatus { get; set; }
        public decimal? AmountDue { get; set; }
        public string? HostedInvoiceUrl { get; set; }
        public DateTime? PublishedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<BuyerProjectLotModel> Lots { get; set; } = [];
        public List<BuyerProjectPackageModel> Packages { get; set; } = [];
        public List<BuyerProjectBidModel> Bids { get; set; } = [];
    }

    public sealed class BuyerProjectSummary
    {
        public Guid Id { get; set; }
        public string ReferenceNumber { get; set; } = "";
        public string? ClientReference { get; set; }
        public string Name { get; set; } = "";
        public string Status { get; set; } = ProjectCustomerStatus.Draft;
        public string Currency { get; set; } = "usd";
        public bool AllowSplitBidding { get; set; }
        public bool OfferWholePackage { get; set; }
        public DateTime? PublishedAt { get; set; }
        public string? ShipToCity { get; set; }
        public string? ShipToState { get; set; }
        public string? ShipToCountry { get; set; }
        public int LotCount { get; set; }
        public int PartCount { get; set; }
        public int BidCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public sealed class BuyerProjectFeaturesModel
    {
        public bool ProjectOrdersEnabled { get; set; }
    }

    public sealed class BuyerProjectListResponse
    {
        public List<BuyerProjectSummary> Projects { get; set; } = [];
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public sealed class BuyerProjectPartStatusModel
    {
        public Guid Id { get; set; }
        public string PartNumber { get; set; } = "";
        public string Status { get; set; } = "";
        public bool QuestionsOpen { get; set; }
        public List<BuyerProjectTimelineEntry> Timeline { get; set; } = [];
    }

    public sealed class BuyerProjectLotStatusModel
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string Status { get; set; } = "";
        public List<ProjectStatusCount> StatusCounts { get; set; } = [];
        public List<BuyerProjectPartStatusModel> Parts { get; set; } = [];
    }

    public sealed class BuyerProjectStatusDocument
    {
        public Guid Id { get; set; }
        public string Status { get; set; } = "";
        public List<ProjectStatusCount> StatusCounts { get; set; } = [];
        public DateTime UpdatedAt { get; set; }
        public List<BuyerProjectLotStatusModel> Lots { get; set; } = [];
    }

    public sealed class BuyerProjectOrderPartModel
    {
        public Guid Id { get; set; }
        public string PartNumber { get; set; } = "";
        public int Quantity { get; set; }
    }

    public sealed class BuyerProjectOrderLineModel
    {
        public Guid BidId { get; set; }
        public string Scope { get; set; } = "";
        public string SupplierLabel { get; set; } = "";
        /// <summary>Buyer price for the awarded work. Quoted shipping is not included in this field.</summary>
        public decimal Amount { get; set; }
        /// <summary>Quoted shipping at cost. Null when the shop omitted it. Not marked up.</summary>
        public decimal? EstimatedShipping { get; set; }
        /// <summary><see cref="BuyerOrderTotal.ShippingNotIncluded"/> when <see cref="EstimatedShipping"/> is null.</summary>
        public string? ShippingNote { get; set; }
        public int LeadDays { get; set; }
        public List<BuyerProjectOrderPartModel> Parts { get; set; } = [];
    }

    public sealed class BuyerProjectOrderModel
    {
        public Guid Id { get; set; }
        public string Status { get; set; } = ProjectPaymentStatus.AwaitingPayment;
        public string PaymentStatus { get; set; } = ProjectPaymentStatus.AwaitingPayment;
        public string? PaymentMethod { get; set; }
        public string? PaymentReference { get; set; }
        public decimal? PaymentAmount { get; set; }
        public DateTime? PaidAt { get; set; }
        public string ChargeStatus { get; set; } = ProjectOrderCharge.NotCharged;
        public string ChargeMessage { get; set; } = "";
        public string Currency { get; set; } = "usd";
        /// <summary>Buyer prices plus quoted shipping at cost. A missing quote adds nothing.</summary>
        public decimal AmountDue { get; set; }
        public string? HostedInvoiceUrl { get; set; }
        /// <summary>Same figure as <see cref="AmountDue"/>.</summary>
        public decimal Total { get; set; }
        /// <summary>Quoted shipping added into <see cref="AmountDue"/>. Zero when every quote was omitted.</summary>
        public decimal Shipping { get; set; }
        /// <summary><see cref="BuyerOrderTotal.ShippingNotIncluded"/> when any line omitted a quote.</summary>
        public string? ShippingNote { get; set; }
        /// <summary>Sum of quotes when every line has one. Null when any line omitted shipping.</summary>
        public decimal? EstimatedShipping { get; set; }
        public decimal? EstimatedAllIn { get; set; }
        public string EstimatedAllInLabel { get; set; } = ProjectShippingEstimate.AllInLabel;
        public bool Replayed { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<BuyerProjectOrderLineModel> Lines { get; set; } = [];
    }

    public sealed class BuyerProjectCreateRequest
    {
        public string? Name { get; set; }
        public string? ClientReference { get; set; }
        public string? Notes { get; set; }
        public string? Currency { get; set; }
        public bool AllowSplitBidding { get; set; } = true;
        public bool OfferWholePackage { get; set; }
        public List<Guid> LotIds { get; set; } = [];
    }

    public sealed class BuyerProjectUpdateRequest
    {
        public string? Name { get; set; }
        public string? Notes { get; set; }
        public bool? AllowSplitBidding { get; set; }
        public bool? OfferWholePackage { get; set; }
    }

    public sealed class BuyerProjectAttachLotsRequest
    {
        public List<Guid> LotIds { get; set; } = [];
    }

    public sealed class BuyerProjectNewLotRequest
    {
        public string? Name { get; set; }
        public string? Process { get; set; }
        public bool SplitBidding { get; set; } = true;
    }

    public sealed class BuyerProjectMoveRequest
    {
        public List<Guid> PartIds { get; set; } = [];
        public Guid? TargetLotId { get; set; }
        public BuyerProjectNewLotRequest? NewLot { get; set; }
    }

    public sealed class BuyerProjectLotUpdateRequest
    {
        public bool SplitBidding { get; set; }
    }

    public sealed class BuyerProjectPackageRequest
    {
        public string? Name { get; set; }
        public List<Guid> LotIds { get; set; } = [];
    }

    public sealed class BuyerProjectBidRequest
    {
        public string? Scope { get; set; }
        public Guid? PartId { get; set; }
        public Guid? LotId { get; set; }
        public Guid? PackageId { get; set; }
        public List<Guid>? PartIds { get; set; }
        public decimal? Amount { get; set; }
        public decimal? EstimatedShipping { get; set; }
        public string? Currency { get; set; }
        public int? LeadDays { get; set; }
        public int? LeadTimeDays { get; set; }
        public string? Notes { get; set; }
        public List<BuyerProjectLotAmountModel>? LotBreakdown { get; set; }
    }

    public sealed class BuyerProjectAwardRequest
    {
        public Guid BidId { get; set; }
    }

    public sealed class BuyerProjectDeclineRequest
    {
        public string? Reason { get; set; }
    }

    public sealed class BuyerProjectMarkPaidRequest
    {
        public string? Method { get; set; }
        public string? Reference { get; set; }
        public decimal? Amount { get; set; }
    }

    public sealed class BuyerProjectQuestionsRequest
    {
        public bool Open { get; set; }
    }

    public sealed class BuyerProjectProgressRequest
    {
        public string? Status { get; set; }
    }

    public sealed class BuyerProjectOrderRequest
    {
        public string? Note { get; set; }
    }
}
