namespace Vectarr.Palooza.Classes.BidLots
{
    public sealed class PackageUploadCounts
    {
        public int LotCount { get; set; }
        public int PartCount { get; set; }
        public int PieceCount { get; set; }
        public int PartFileCount { get; set; }
        public int ReferenceFileCount { get; set; }
        public int ErrorCount { get; set; }
        public int WarningCount { get; set; }
    }

    public sealed class PackageUploadLotModel
    {
        public string? LotId { get; set; }
        public string Name { get; set; } = "";
        public string? Kind { get; set; }
        public int PartCount { get; set; }
        public int PieceCount { get; set; }
        public int PartFileCount { get; set; }
        public int ReferenceFileCount { get; set; }
        public bool FinishingOnly { get; set; }
    }

    /// <summary>
    /// Buyer status page for one package upload. This is not a parts-list editor.
    /// </summary>
    public class PackageUploadPageModel
    {
        public Guid UploadId { get; set; }
        public string Status { get; set; } = PackageUploadStatuses.Draft;
        public string Outcome { get; set; } = PackageUploadOutcomes.Pending;
        public string Title { get; set; } = "Package upload";
        public string? ClientReference { get; set; }
        public string Summary { get; set; } = "";
        public PackageUploadCounts Counts { get; set; } = new();
        public List<PackageUploadLotModel> Lots { get; set; } = [];
        public List<Guid> BidLotIds { get; set; } = [];
        public DateTime? PublishedAt { get; set; }
        public string? PublishedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ValidatedAt { get; set; }
        public bool Replayed { get; set; }
    }

    public sealed class PackageUploadValidationModel : PackageUploadPageModel
    {
        public List<BidLotIssue> Errors { get; set; } = [];
        public List<BidLotIssue> Warnings { get; set; } = [];
    }

    public sealed class PackageUploadAlertModel
    {
        public Guid Id { get; set; }
        public Guid UploadId { get; set; }
        public int OwnerIdentityId { get; set; }
        public string Outcome { get; set; } = "";
        public int ErrorCount { get; set; }
        public int WarningCount { get; set; }
        public string Summary { get; set; } = "";
        public string Status { get; set; } = PackageUploadAlertStatuses.Open;
        public DateTime CreatedAt { get; set; }
    }

    public sealed class PackageUploadAlertListResponse
    {
        public List<PackageUploadAlertModel> Alerts { get; set; } = [];
    }

    public sealed class PackageUploadReport
    {
        public string Outcome { get; set; } = PackageUploadOutcomes.Invalid;
        public PackageUploadCounts Counts { get; set; } = new();
        public List<PackageUploadLotModel> Lots { get; set; } = [];
        public List<BidLotIssue> Errors { get; set; } = [];
        public List<BidLotIssue> Warnings { get; set; } = [];
        public BidLotAssembler.Result Assembly { get; set; } = new();

        public bool HasErrors => Errors.Count > 0;
    }
}
