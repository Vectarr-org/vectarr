namespace Vectarr.Palooza.Classes.Projects
{
    public sealed class ProjectMessage
    {
        public ProjectMessage()
        {
        }

        public ProjectMessage(string message)
        {
            Message = message;
        }

        public string Message { get; set; } = "";
    }

    public sealed class ProjectWriteRequest
    {
        public string? Name { get; set; }
        public string? CustomerDisplayName { get; set; }
        public string? Notes { get; set; }
        public decimal? DefaultMarkupPercent { get; set; }
        public decimal? UsdToInrRate { get; set; }
        public string? ExchangeRateSourceNote { get; set; }
        public string? TaxLabel { get; set; }
    }

    public sealed class ProjectFileLinkWriteRequest
    {
        public string? Url { get; set; }
        public string? Label { get; set; }
    }

    public sealed class ProjectOptionWriteRequest
    {
        public string? Label { get; set; }
        public string? SupplierName { get; set; }
        public decimal? UnitCost { get; set; }
        public string? CostCurrency { get; set; }
        public decimal? MarkupPercentOverride { get; set; }
        public string? CustomerNote { get; set; }
    }

    public sealed class ProjectLineWriteRequest
    {
        public string? PartNumber { get; set; }
        public string? Description { get; set; }
        public string? Kind { get; set; }
        public int? PilotQuantity { get; set; }
        public string? Status { get; set; }
        public string? CustomerNeed { get; set; }
        public string? LeadTime { get; set; }
        public string? Shipping { get; set; }
        public int? SortOrder { get; set; }

        /// <summary>On update, null leaves existing links. An empty array clears them. Ignored option lists are not accepted here except on create.</summary>
        public List<ProjectFileLinkWriteRequest>? FileLinks { get; set; }

        /// <summary>Used only when creating a line. Updates go through the option endpoints.</summary>
        public List<ProjectOptionWriteRequest>? Options { get; set; }
    }

    public sealed class ProjectShareLinkState
    {
        public bool Active { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? RevokedAt { get; set; }
    }

    public sealed class ProjectShareLinkResponse
    {
        public string Token { get; set; } = "";
        public string CustomerPath { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    public sealed class ProjectSummary
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? CustomerDisplayName { get; set; }
        public decimal DefaultMarkupPercent { get; set; }
        public decimal? UsdToInrRate { get; set; }
        public string? TaxLabel { get; set; }
        public int LineCount { get; set; }
        public bool HasActiveShareLink { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public sealed class ProjectListResponse
    {
        public List<ProjectSummary> Projects { get; set; } = new();
    }

    public sealed class ProjectFileLinkModel
    {
        public int Id { get; set; }
        public string Url { get; set; } = "";
        public string? Label { get; set; }
    }

    public sealed class ProjectOptionModel
    {
        public int Id { get; set; }
        public string Label { get; set; } = "";
        public string? SupplierName { get; set; }
        public decimal? UnitCost { get; set; }
        public string CostCurrency { get; set; } = ProjectVocabulary.Usd;
        public decimal? MarkupPercentOverride { get; set; }
        public decimal AppliedMarkupPercent { get; set; }
        public string? CustomerNote { get; set; }
        public decimal? UnitPriceUsd { get; set; }
        public decimal? UnitPriceInr { get; set; }
        public decimal? LinePriceUsd { get; set; }
        public decimal? LinePriceInr { get; set; }
        public int SortOrder { get; set; }
    }

    public sealed class ProjectLineModel
    {
        public int Id { get; set; }
        public string PartNumber { get; set; } = "";
        public string Description { get; set; } = "";
        public string Kind { get; set; } = "";
        public int PilotQuantity { get; set; }
        public string Status { get; set; } = "";
        public string? CustomerNeed { get; set; }
        public string? LeadTime { get; set; }
        public string? Shipping { get; set; }
        public int SortOrder { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<ProjectFileLinkModel> FileLinks { get; set; } = new();
        public List<ProjectOptionModel> Options { get; set; } = new();
    }

    public sealed class ProjectChangeModel
    {
        public int Id { get; set; }
        public int? LineId { get; set; }
        public string? PartNumber { get; set; }
        public int? OptionId { get; set; }
        public string? OptionLabel { get; set; }
        public string Field { get; set; } = "";
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        public DateTime ChangedAt { get; set; }
        public string ChangedBy { get; set; } = "";
    }

    /// <summary>
    /// Change row on the share-token page. The editor's name and email stay on the admin payload.
    /// </summary>
    public sealed class PublicProjectChangeModel
    {
        public int Id { get; set; }
        public int? LineId { get; set; }
        public string? PartNumber { get; set; }
        public int? OptionId { get; set; }
        public string? OptionLabel { get; set; }
        public string Field { get; set; } = "";
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        public DateTime ChangedAt { get; set; }
    }

    public sealed class ProjectDetail
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? CustomerDisplayName { get; set; }
        public string? Notes { get; set; }
        public decimal DefaultMarkupPercent { get; set; }
        public decimal? UsdToInrRate { get; set; }
        public string? ExchangeRateSourceNote { get; set; }
        public string? TaxLabel { get; set; }
        public ProjectShareLinkState ShareLink { get; set; } = new();
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<ProjectLineModel> Lines { get; set; } = new();
        public List<ProjectChangeModel> RecentChanges { get; set; } = new();
    }

    public sealed class ProjectImportResult
    {
        public int CreatedLines { get; set; }
        public int UpdatedLines { get; set; }
        public int CreatedOptions { get; set; }
        public int UpdatedOptions { get; set; }
        public int AddedFileLinks { get; set; }
        public List<ProjectCsvIssue> Issues { get; set; } = new();
    }

    public sealed class ProjectBulkUpdateResult
    {
        public int Updated { get; set; }
    }

    public sealed class PublicProjectOptionModel
    {
        public int Id { get; set; }
        public string Label { get; set; } = "";
        public string? CustomerNote { get; set; }
        public decimal? UnitPriceUsd { get; set; }
        public decimal? UnitPriceInr { get; set; }
        public decimal? LinePriceUsd { get; set; }
        public decimal? LinePriceInr { get; set; }
    }

    public sealed class PublicProjectLineModel
    {
        public int Id { get; set; }
        public string PartNumber { get; set; } = "";
        public string Description { get; set; } = "";
        public string Kind { get; set; } = "";
        public int PilotQuantity { get; set; }
        public string Status { get; set; } = "";
        public string? CustomerNeed { get; set; }
        public string? LeadTime { get; set; }
        public string? Shipping { get; set; }
        public int SortOrder { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<ProjectFileLinkModel> FileLinks { get; set; } = new();
        public List<PublicProjectOptionModel> Options { get; set; } = new();
    }

    /// <summary>
    /// Customer page payload. Do not add supplier, cost, currency, markup, rate, or internal notes here.
    /// </summary>
    public sealed class PublicProjectResponse
    {
        public string Name { get; set; } = "";
        public string? TaxLabel { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<PublicProjectLineModel> Lines { get; set; } = new();
        public List<PublicProjectChangeModel> RecentChanges { get; set; } = new();
    }
}
