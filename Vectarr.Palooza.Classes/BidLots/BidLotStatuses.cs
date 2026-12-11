namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Stored and buyer-visible status strings. The API always uses these camelCase values.
    /// </summary>
    public static class BidLotStatuses
    {
        public const string Draft = "draft";
        public const string Open = "open";
        public const string BidsReceived = "bidsReceived";
        public const string Closed = "closed";
        public const string Cancelled = "cancelled";
        public const string Awarded = "awarded";

        public static readonly string[] LotStored = [Draft, Open, Closed, Cancelled];
        public static readonly string[] PartStored = [Draft, Open, Closed, Cancelled, Awarded];

        /// <summary>
        /// A stored "open" lot or part reads as "bidsReceived" once a buyer-visible bid exists.
        /// Nothing else is invented.
        /// </summary>
        public static string Effective(string? stored, int bidCount)
        {
            if (string.Equals(stored, Open, StringComparison.Ordinal) && bidCount > 0)
            {
                return BidsReceived;
            }

            return string.IsNullOrWhiteSpace(stored) ? Open : stored;
        }
    }

    public static class BidLotBidStatuses
    {
        public const string Received = "received";
        public const string Withdrawn = "withdrawn";
        public const string Awarded = "awarded";
        public const string Declined = "declined";
    }

    public static class BidLotIssueSeverity
    {
        public const string Error = "error";
        public const string Warning = "warning";
    }

    public static class BidLotIssueCode
    {
        public const string BadRow = "badRow";
        public const string DuplicatePart = "duplicatePart";
        public const string DuplicateFile = "duplicateFile";
        public const string MissingFile = "missingFile";
        public const string UnmatchedFile = "unmatchedFile";
        public const string NoFile = "noFile";
        public const string BadExtension = "badExtension";
        public const string EmptyFile = "emptyFile";
        public const string Manifest = "manifest";
        public const string Archive = "archive";
        public const string UnknownColumn = "unknownColumn";
        public const string DefaultName = "defaultName";
        public const string IgnoredFile = "ignoredFile";
        public const string AmbiguousFile = "ambiguousFile";
        public const string Catalog = "catalog";
        public const string ManifestConflict = "manifestConflict";
        public const string BadMaterial = "badMaterial";
        public const string Unreadable = "unreadableFile";
    }

    public static class PackageUploadStatuses
    {
        public const string Draft = "draft";
        public const string Published = "published";
    }

    public static class PackageUploadOutcomes
    {
        public const string Pending = "pending";
        public const string Valid = "valid";
        public const string ValidWithWarnings = "validWithWarnings";
        public const string Invalid = "invalid";
    }

    public static class PackageUploadAlertStatuses
    {
        public const string Open = "open";
        public const string Acknowledged = "acknowledged";
    }
}
