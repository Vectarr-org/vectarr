namespace Vectarr.Palooza.Classes.BidLots
{
    public sealed class BidLotShipTo
    {
        public string? City { get; set; }
        public string? State { get; set; }
        public string? PostalCode { get; set; }
        public string? Country { get; set; }

        public bool IsEmpty =>
            string.IsNullOrWhiteSpace(City)
            && string.IsNullOrWhiteSpace(State)
            && string.IsNullOrWhiteSpace(PostalCode)
            && string.IsNullOrWhiteSpace(Country);
    }

    public sealed class BidLotManifestPart
    {
        public int? Row { get; set; }
        public string? LotId { get; set; }
        public string? LotName { get; set; }
        public string? PartNumber { get; set; }
        public string? PartName { get; set; }
        public string? Description { get; set; }
        public int? Quantity { get; set; }
        public string? Material { get; set; }
        public string? Process { get; set; }
        public string? ProcessDetail { get; set; }
        public string? ThicknessMm { get; set; }
        public string? SizeMm { get; set; }
        public string? Hands { get; set; }
        public string? FinishCode { get; set; }
        public string? FinishText { get; set; }
        public string? FinishLotId { get; set; }
        public int? QtyPerCart { get; set; }
        public string? Requirements { get; set; }
        public int? FileCount { get; set; }
        public string? Notes { get; set; }
        public string? ClientReference { get; set; }
        public BidLotShipTo? ShipTo { get; set; }
        public List<string> Files { get; set; } = [];
        public List<string> ReferenceFiles { get; set; } = [];
        public DateTime? BidDeadline { get; set; }
        /// <summary>Set when the lot is finishing-only and is not expected to include CAD.</summary>
        public bool FinishingOnly { get; set; }

        public string LotKey => !string.IsNullOrWhiteSpace(LotId) ? LotId.Trim() : (LotName ?? "").Trim();
    }

    public sealed class BidLotCatalogRow
    {
        public int? Row { get; set; }
        public string? LotId { get; set; }
        public string? Name { get; set; }
        public string? Kind { get; set; }
        public string? Process { get; set; }
        public int? PartCount { get; set; }
        public int? PieceCount { get; set; }
        public string? Folder { get; set; }
        public string? Notes { get; set; }
        public List<string> PartNumbers { get; set; } = [];
        public List<string> ReferenceFiles { get; set; } = [];

        public string LotKey => !string.IsNullOrWhiteSpace(LotId) ? LotId.Trim() : (Name ?? "").Trim();
    }

    public sealed class BidLotManifestDocument
    {
        public string? Name { get; set; }
        public string? Notes { get; set; }
        public string? ClientReference { get; set; }
        public string? Kind { get; set; }
        public string? Process { get; set; }
        public string? Folder { get; set; }
        public BidLotShipTo? ShipTo { get; set; }
        public DateTime? BidDeadline { get; set; }
        public List<string> ReferenceFiles { get; set; } = [];
        public List<BidLotManifestPart> Parts { get; set; } = [];
    }

    public sealed class BidLotIssue
    {
        public string Severity { get; set; } = BidLotIssueSeverity.Error;
        public string Code { get; set; } = BidLotIssueCode.BadRow;
        public int? Row { get; set; }
        public string? PartNumber { get; set; }
        public string? File { get; set; }
        public string Message { get; set; } = "";
    }

    public sealed class BidLotManifestParseResult
    {
        public BidLotManifestDocument Document { get; set; } = new();
        public List<BidLotCatalogRow> CatalogRows { get; set; } = [];
        public List<BidLotIssue> Issues { get; set; } = [];

        public bool HasErrors => Issues.Exists(issue => issue.Severity == BidLotIssueSeverity.Error);
    }

    public sealed class BidLotIncomingFile
    {
        /// <summary>Path inside the zip, or the uploaded file name. Never starts with a slash.</summary>
        public string RelativePath { get; set; } = "";
        public string FileName { get; set; } = "";
        public long Length { get; set; }
        public string? Sha256 { get; set; }
    }

    public sealed class BidLotPartMatch
    {
        public BidLotManifestPart Part { get; set; } = new();
        public List<BidLotIncomingFile> Files { get; set; } = [];
    }

    public sealed class BidLotReferenceRequest
    {
        public string LotKey { get; set; } = "";
        public List<string> Files { get; set; } = [];
    }

    public sealed class BidLotReferenceMatch
    {
        public string LotKey { get; set; } = "";
        public List<BidLotIncomingFile> Files { get; set; } = [];
    }

    public sealed class BidLotMatchResult
    {
        public List<BidLotPartMatch> Parts { get; set; } = [];
        public List<BidLotReferenceMatch> ReferenceMatches { get; set; } = [];
        public List<BidLotIssue> Issues { get; set; } = [];
    }

    /// <summary>
    /// What the bidding shop gets back. Public part fields plus that shop's own bids.
    /// No other shop's price, lead time, notes, or estimated shipping, and no buyer postal code or identity.
    /// </summary>
    public sealed class ShopOwnBid
    {
        public Guid Id { get; set; }
        public string Status { get; set; } = BidLotBidStatuses.Received;
        public decimal? Amount { get; set; }
        public string? Currency { get; set; }
        public int? LeadTimeDays { get; set; }
        /// <summary>Estimated shipping quoted by this shop. Display only. Not added to <see cref="Amount"/>.</summary>
        public decimal? EstimatedShipping { get; set; }
        public string? Notes { get; set; }
        public DateTime ReceivedAt { get; set; }
    }

    public sealed class ShopBidView
    {
        public string PartId { get; set; } = "";
        public string Name { get; set; } = "";
        public string PartNumber { get; set; } = "";
        public string Process { get; set; } = "";
        public string ProcessKind { get; set; } = "";
        public string Material { get; set; } = "";
        public int Quantity { get; set; }
        public string City { get; set; } = "";
        public string State { get; set; } = "";
        public string Country { get; set; } = "";
        public string Status { get; set; } = "";
        public List<ShopOwnBid> Bids { get; set; } = [];
    }

    /// <summary>Buyer-visible bid. No shop name, workshop id, or supplier identity.</summary>
    public sealed class BidLotBidBuyerModel
    {
        public Guid Id { get; set; }
        public string Status { get; set; } = BidLotBidStatuses.Received;
        public decimal? Amount { get; set; }
        public string? Currency { get; set; }
        /// <summary>Lead time in days. Separate from price.</summary>
        public int? LeadTimeDays { get; set; }
        /// <summary>Same value as <see cref="LeadTimeDays"/>. Kept so earlier clients still read leadDays.</summary>
        public int? LeadDays { get; set; }
        /// <summary>Estimated shipping quoted by the shop. Display only. Not added to <see cref="Amount"/>.</summary>
        public decimal? EstimatedShipping { get; set; }
        public string? Notes { get; set; }
        public string? DeclineReason { get; set; }
        public DateTime ReceivedAt { get; set; }
    }

    public sealed class BidLotFileBuyerModel
    {
        public Guid Id { get; set; }
        public string FileName { get; set; } = "";
        public string? ContentType { get; set; }
        public long ByteSize { get; set; }
    }

    public sealed class BidLotPartBuyerModel
    {
        public Guid Id { get; set; }
        public string? ClientReference { get; set; }
        public string PartNumber { get; set; } = "";
        public string? PartName { get; set; }
        public int Quantity { get; set; }
        public string? Description { get; set; }
        public string? Material { get; set; }
        public string? Process { get; set; }
        public string? ProcessDetail { get; set; }
        public string? ThicknessMm { get; set; }
        public string? SizeMm { get; set; }
        public string? Hands { get; set; }
        public string? FinishCode { get; set; }
        public string? FinishText { get; set; }
        public string? FinishLotId { get; set; }
        public int? QtyPerCart { get; set; }
        public string? Requirements { get; set; }
        public string? Notes { get; set; }
        public string Status { get; set; } = BidLotStatuses.Open;
        public string ReviewStatus { get; set; } = "published";
        /// <summary>lot when every ship-to field comes from the lot; part when this part set any field.</summary>
        public string ShipToSource { get; set; } = "lot";
        public BidLotShipTo? ShipTo { get; set; }
        public int SortOrder { get; set; }
        public DateTime? BidDeadline { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<BidLotFileBuyerModel> Files { get; set; } = [];
        public List<BidLotBidBuyerModel> Bids { get; set; } = [];
    }

    public sealed class BidLotBuyerModel
    {
        public Guid Id { get; set; }
        public string ReferenceNumber { get; set; } = "";
        public string? ClientReference { get; set; }
        public string Name { get; set; } = "";
        public string Status { get; set; } = BidLotStatuses.Open;
        public string ReviewStatus { get; set; } = "published";
        public string? Notes { get; set; }
        public string? Kind { get; set; }
        public string? Process { get; set; }
        public string? Folder { get; set; }
        /// <summary>Null until a Vectarr admin publishes the lot to the public library.</summary>
        public DateTime? PublishedAt { get; set; }
        public DateTime? BidDeadline { get; set; }
        public BidLotShipTo? ShipTo { get; set; }
        public List<BidLotFileBuyerModel> ReferenceFiles { get; set; } = [];
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<BidLotPartBuyerModel> Parts { get; set; } = [];
    }

    public sealed class BidLotSummaryModel
    {
        public Guid Id { get; set; }
        public string ReferenceNumber { get; set; } = "";
        public string? ClientReference { get; set; }
        public string Name { get; set; } = "";
        public string Status { get; set; } = BidLotStatuses.Open;
        public int PartCount { get; set; }
        public int BidCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public sealed class BidLotListResponse
    {
        public List<BidLotSummaryModel> Lots { get; set; } = [];
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    /// <summary>
    /// What a shop sees. Ship-to is the lot or part address, never the buyer's profile.
    /// No buyer identity, no other shop's bid, no internal cost.
    /// </summary>
    public sealed class BidLotShopModel
    {
        public Guid Id { get; set; }
        public string ReferenceNumber { get; set; } = "";
        public string Name { get; set; } = "";
        public string Status { get; set; } = BidLotStatuses.Open;
        public string? Kind { get; set; }
        public string? Process { get; set; }
        public string? Notes { get; set; }
        public BidLotShipTo? ShipTo { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<BidLotFileBuyerModel> ReferenceFiles { get; set; } = [];
        public List<BidLotShopPartModel> Parts { get; set; } = [];
    }

    public sealed class BidLotShopPartModel
    {
        public Guid Id { get; set; }
        public string PartNumber { get; set; } = "";
        public string? PartName { get; set; }
        public string? Description { get; set; }
        public int Quantity { get; set; }
        public string? Material { get; set; }
        public string? Process { get; set; }
        public string? ProcessDetail { get; set; }
        public string? ThicknessMm { get; set; }
        public string? SizeMm { get; set; }
        public string? Hands { get; set; }
        public string? FinishCode { get; set; }
        public string? FinishText { get; set; }
        public string? FinishLotId { get; set; }
        public int? QtyPerCart { get; set; }
        public string? Requirements { get; set; }
        public string? Notes { get; set; }
        public string ShipToSource { get; set; } = "lot";
        public BidLotShipTo? ShipTo { get; set; }
        public List<BidLotFileBuyerModel> Files { get; set; } = [];
    }

    public sealed class BidLotShopListResponse
    {
        public List<BidLotShopModel> Lots { get; set; } = [];
    }

    public sealed class BidLotBulkSummary
    {
        public int LotCount { get; set; }
        public int PartCount { get; set; }
        public int PieceCount { get; set; }
        public int MatchedFileCount { get; set; }
        public int PartFileCount { get; set; }
        public int ReferenceFileCount { get; set; }
        public int ErrorCount { get; set; }
        public int WarningCount { get; set; }
    }

    public sealed class BidLotBulkResult
    {
        public bool Valid { get; set; }
        public bool DryRun { get; set; }
        public bool Created { get; set; }
        public bool Replayed { get; set; }
        public string? RequestHash { get; set; }
        /// <summary>Set when the upload created exactly one lot. Multiple lots are returned in <see cref="Lots"/>.</summary>
        public BidLotBuyerModel? Lot { get; set; }
        public List<BidLotBuyerModel> Lots { get; set; } = [];
        public BidLotBulkSummary Summary { get; set; } = new();
        public List<BidLotIssue> Issues { get; set; } = [];
    }

    public class BuyerApiKeyModel
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public string Prefix { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? LastUsedAt { get; set; }
        public DateTime? RevokedAt { get; set; }
    }

    public sealed class BuyerApiKeyCreatedModel : BuyerApiKeyModel
    {
        /// <summary>Shown once. Only the SHA-256 hash is stored.</summary>
        public string Secret { get; set; } = "";
    }

    public sealed class BuyerApiKeyListResponse
    {
        public List<BuyerApiKeyModel> Keys { get; set; } = [];
    }

    public sealed class ApiMessage
    {
        public string? Code { get; set; }
        public string Message { get; set; } = "";
    }
}
