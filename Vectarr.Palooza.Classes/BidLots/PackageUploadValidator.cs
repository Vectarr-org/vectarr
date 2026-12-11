namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Checks a package upload: every referenced file is present, part/piece/lot counts agree with
    /// the manifest, CAD and drawing extensions are allowed, CSV columns and quantities are valid,
    /// materials are well formed, and empty or unreadable zip entries are reported.
    /// Nothing here publishes a lot.
    /// </summary>
    public static class PackageUploadValidator
    {
        public static PackageUploadReport Check(
            string? manifestText,
            string? manifestFormat,
            string? catalogText,
            IReadOnlyList<BidLotIncomingFile> files,
            string? alternateManifestText = null,
            string? lotJsonText = null)
        {
            var assembly = BidLotAssembler.Assemble(
                manifestText,
                manifestFormat,
                catalogText,
                lotJsonText,
                null,
                files,
                alternateManifestText);
            return From(assembly);
        }

        public static PackageUploadReport CheckZip(BidLotZipInspection inspection)
        {
            var files = inspection.Files.Select(file => new BidLotIncomingFile
            {
                RelativePath = file.RelativePath,
                FileName = file.FileName,
                Length = file.Length,
                Sha256 = file.Sha256
            }).ToList();
            var assembly = BidLotAssembler.Assemble(
                inspection.ManifestText,
                inspection.ManifestFormat,
                inspection.LotsCatalogText,
                inspection.LotJsonText,
                null,
                files,
                inspection.AlternateManifestText);
            assembly.Issues.InsertRange(0, inspection.Issues);
            return From(assembly);
        }

        public static PackageUploadReport From(BidLotAssembler.Result assembly)
        {
            var errors = assembly.Issues.Where(issue => issue.Severity == BidLotIssueSeverity.Error).ToList();
            var warnings = assembly.Issues.Where(issue => issue.Severity == BidLotIssueSeverity.Warning).ToList();
            var partFiles = assembly.PartMatches.Sum(match => match.Files.Count);
            var referenceFiles = assembly.ReferenceMatches.Sum(match => match.Files.Count);
            var counts = new PackageUploadCounts
            {
                LotCount = assembly.Lots.Count,
                PartCount = assembly.Lots.Sum(lot => lot.Parts.Count),
                PieceCount = assembly.Lots.Sum(lot => lot.Parts.Sum(part => part.Quantity ?? 0)),
                PartFileCount = partFiles,
                ReferenceFileCount = referenceFiles,
                ErrorCount = errors.Count,
                WarningCount = warnings.Count
            };
            var outcome = errors.Count > 0
                ? PackageUploadOutcomes.Invalid
                : warnings.Count > 0
                    ? PackageUploadOutcomes.ValidWithWarnings
                    : assembly.Lots.Count == 0
                        ? PackageUploadOutcomes.Invalid
                        : PackageUploadOutcomes.Valid;
            if (assembly.Lots.Count == 0 && errors.Count == 0)
            {
                errors.Add(new BidLotIssue
                {
                    Severity = BidLotIssueSeverity.Error,
                    Code = BidLotIssueCode.Manifest,
                    Message = "The package has no lots."
                });
                counts.ErrorCount = errors.Count;
                outcome = PackageUploadOutcomes.Invalid;
            }

            return new PackageUploadReport
            {
                Outcome = outcome,
                Counts = counts,
                Lots = assembly.Lots.Select(lot => ToLot(lot, assembly)).ToList(),
                Errors = errors,
                Warnings = warnings,
                Assembly = assembly
            };
        }

        public static string Summary(PackageUploadCounts counts, string outcome)
        {
            var sentence = counts.LotCount + " lots, " + counts.PartCount + " parts, " + counts.PieceCount
                + " pieces, " + counts.PartFileCount + " part files, " + counts.ReferenceFileCount + " lot reference files.";
            var tail = outcome switch
            {
                PackageUploadOutcomes.Valid => " Valid.",
                PackageUploadOutcomes.ValidWithWarnings => " Valid with warnings.",
                PackageUploadOutcomes.Pending => " Waiting for a zip.",
                _ => " Invalid."
            };
            return sentence + tail;
        }

        private static PackageUploadLotModel ToLot(BidLotManifestDocument lot, BidLotAssembler.Result assembly)
        {
            var key = string.IsNullOrWhiteSpace(lot.ClientReference) ? (lot.Name ?? "") : lot.ClientReference;
            var partIds = new HashSet<BidLotManifestPart>(lot.Parts);
            var partFileCount = assembly.PartMatches.Where(match => partIds.Contains(match.Part)).Sum(match => match.Files.Count);
            var referenceCount = assembly.ReferenceMatches
                .Where(match => string.Equals(match.LotKey, key, StringComparison.OrdinalIgnoreCase))
                .Sum(match => match.Files.Count);
            return new PackageUploadLotModel
            {
                LotId = lot.ClientReference,
                Name = lot.Name ?? "",
                Kind = lot.Kind,
                PartCount = lot.Parts.Count,
                PieceCount = lot.Parts.Sum(part => part.Quantity ?? 0),
                PartFileCount = partFileCount,
                ReferenceFileCount = referenceCount,
                FinishingOnly = lot.Parts.Count > 0 && lot.Parts.All(part => part.FinishingOnly) && partFileCount == 0
            };
        }
    }
}
