using System.ComponentModel.DataAnnotations.Schema;

namespace Vectarr.Palooza.Model
{
    /// <summary>
    /// One buyer package upload. Stays draft until a buyer or a Vectarr admin publishes it.
    /// </summary>
    [Table("Quote.PackageUploads")]
    public class PackageUpload : BaseModel
    {
        public Guid PublicId { get; set; }
        public int OwnerIdentityId { get; set; }
        public string Status { get; set; } = "draft";
        public string Outcome { get; set; } = "pending";
        public string? ClientReference { get; set; }
        public string? IdempotencyKey { get; set; }
        public int LotCount { get; set; }
        public int PartCount { get; set; }
        public int PieceCount { get; set; }
        public int PartFileCount { get; set; }
        public int ReferenceFileCount { get; set; }
        public int ErrorCount { get; set; }
        public int WarningCount { get; set; }
        public string? ReportJson { get; set; }
        public string? LotPublicIds { get; set; }
        public DateTime? ValidatedAt { get; set; }
        public DateTime? PublishedAt { get; set; }
        public string? PublishedBy { get; set; }
    }

    [Table("Quote.PackageUploadAlerts")]
    public class PackageUploadAlert : BaseModel
    {
        public Guid PublicId { get; set; }
        public int PackageUploadId { get; set; }
        public virtual PackageUpload? PackageUpload { get; set; }
        public int OwnerIdentityId { get; set; }
        public string Outcome { get; set; } = "";
        public int ErrorCount { get; set; }
        public int WarningCount { get; set; }
        public string Summary { get; set; } = "";
        public string Status { get; set; } = "open";
        public DateTime? AcknowledgedAt { get; set; }
    }
}
