namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Turns a manifest, an optional lots.csv, and uploaded files into one or more bid lots.
    /// Parts are grouped by lot_id, then lot_name. One bad row rejects the whole upload.
    /// </summary>
    public static class BidLotAssembler
    {
        public sealed class Result
        {
            public List<BidLotManifestDocument> Lots { get; set; } = [];
            public List<BidLotPartMatch> PartMatches { get; set; } = [];
            public List<BidLotReferenceMatch> ReferenceMatches { get; set; } = [];
            public List<BidLotCatalogRow> CatalogRows { get; set; } = [];
            public List<BidLotIssue> Issues { get; set; } = [];
            public string? RequestHash { get; set; }
            public bool HasErrors => Issues.Exists(issue => issue.Severity == BidLotIssueSeverity.Error);
        }

        public static Result Assemble(
            string? manifestText,
            string? manifestFormat,
            string? catalogText,
            string? lotJsonText,
            BidLotManifestDocument? formDefaults,
            IReadOnlyList<BidLotIncomingFile> files,
            string? alternateManifestText = null)
        {
            var result = new Result();
            var parsed = BidLotManifestParser.Parse(manifestText, manifestFormat);
            result.Issues.AddRange(parsed.Issues);
            NoteManifestConflict(manifestFormat, alternateManifestText, parsed, result.Issues);

            if (!string.IsNullOrWhiteSpace(catalogText))
            {
                var catalog = BidLotManifestParser.ParseCatalog(catalogText);
                result.Issues.AddRange(catalog.Issues);
                ApplyCatalog(parsed, catalog, result.Issues);
            }

            BidLotManifestDocument? lotDefaults = null;
            if (!string.IsNullOrWhiteSpace(lotJsonText))
            {
                var lotJson = BidLotManifestParser.Parse(lotJsonText, "json", requireParts: false);
                result.Issues.AddRange(lotJson.Issues.Where(issue => issue.Code != BidLotIssueCode.Manifest || lotJson.Document.Parts.Count > 0));
                lotDefaults = lotJson.Document;
            }

            var groups = parsed.Document.Parts
                .GroupBy(part => part.LotKey, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var singleUngrouped = groups.Count == 1 && string.IsNullOrWhiteSpace(groups[0].Key);
            if (groups.Count == 0 && !parsed.HasErrors)
            {
                result.Issues.Add(Error("The manifest has no parts."));
            }

            if (groups.Count > BidLotLimits.MaxLots)
            {
                result.Issues.Add(Error("One upload can contain at most " + BidLotLimits.MaxLots + " lots."));
            }

            foreach (var group in groups)
            {
                var parts = group.ToList();
                if (parts.Count > BidLotLimits.MaxPartsPerLot)
                {
                    result.Issues.Add(Error("Lot \"" + group.Key + "\" has more than " + BidLotLimits.MaxPartsPerLot + " parts."));
                }

                var first = parts[0];
                var catalogRow = parsed.CatalogRows.FirstOrDefault(row =>
                    string.Equals(row.LotKey, group.Key, StringComparison.OrdinalIgnoreCase));
                var document = new BidLotManifestDocument
                {
                    ClientReference = string.IsNullOrWhiteSpace(group.Key)
                        ? (singleUngrouped ? parsed.Document.ClientReference : null)
                        : (first.LotId ?? group.Key),
                    Name = catalogRow?.Name
                        ?? parts.Select(part => part.LotName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
                        ?? (singleUngrouped ? parsed.Document.Name : null),
                    Notes = singleUngrouped ? parsed.Document.Notes : null,
                    Kind = catalogRow?.Kind,
                    Process = catalogRow?.Process,
                    Folder = catalogRow?.Folder,
                    ShipTo = SharedShip(parts) ?? (singleUngrouped ? parsed.Document.ShipTo : null),
                    BidDeadline = singleUngrouped ? parsed.Document.BidDeadline : null,
                    Parts = parts,
                    ReferenceFiles = catalogRow?.ReferenceFiles.ToList() ?? []
                };
                foreach (var part in parts)
                {
                    foreach (var file in part.ReferenceFiles)
                    {
                        if (!document.ReferenceFiles.Contains(file, StringComparer.OrdinalIgnoreCase))
                        {
                            document.ReferenceFiles.Add(file);
                        }
                    }
                }

                var finishing = IsFinishing(document.Kind);
                if (finishing)
                {
                    foreach (var part in parts)
                    {
                        part.FinishingOnly = true;
                    }
                }
                if (string.IsNullOrWhiteSpace(document.Name))
                {
                    document.Name = string.IsNullOrWhiteSpace(group.Key) ? null : group.Key;
                }

                BidLotManifestParser.ApplyDefaults(document, lotDefaults);
                BidLotManifestParser.ApplyDefaults(document, formDefaults);
                if (string.IsNullOrWhiteSpace(document.Name))
                {
                    document.Name = "Bid lot " + (parts[0].PartNumber ?? "parts");
                    result.Issues.Add(new BidLotIssue
                    {
                        Severity = BidLotIssueSeverity.Warning,
                        Code = BidLotIssueCode.DefaultName,
                        PartNumber = parts[0].PartNumber,
                        Message = "No lot name was provided. The lot was named \"" + document.Name + "\"."
                    });
                }

                var lotError = BidLotManifestParser.ValidateLotFields(document);
                if (lotError != null)
                {
                    result.Issues.Add(Error(lotError));
                }

                result.Lots.Add(document);
            }

            result.CatalogRows = parsed.CatalogRows;
            var matchParts = result.Lots.SelectMany(lot => lot.Parts).ToList();
            var references = result.Lots
                .Select(lot => new BidLotReferenceRequest
                {
                    LotKey = string.IsNullOrWhiteSpace(lot.ClientReference) ? (lot.Name ?? "") : lot.ClientReference,
                    Files = lot.ReferenceFiles
                })
                .ToList();
            var matched = BidLotFileMatcher.Match(matchParts, files, references);
            result.Issues.AddRange(matched.Issues);
            result.PartMatches = matched.Parts;
            result.ReferenceMatches = matched.ReferenceMatches;
            result.RequestHash = BidLotRequestHasher.Hash(result.Lots, files);
            return result;
        }

        private static void NoteManifestConflict(string? manifestFormat, string? alternateManifestText, BidLotManifestParseResult primary, List<BidLotIssue> issues)
        {
            if (string.IsNullOrWhiteSpace(alternateManifestText))
            {
                return;
            }

            var format = (manifestFormat ?? "").Trim().ToLowerInvariant();
            if (format is not ("csv" or ".csv" or "tsv" or ".tsv"))
            {
                return;
            }

            var json = BidLotManifestParser.Parse(alternateManifestText, "json", requireParts: false);
            if (json.Document.Parts.Count == 0)
            {
                if (json.HasErrors)
                {
                    issues.Add(new BidLotIssue
                    {
                        Severity = BidLotIssueSeverity.Warning,
                        Code = BidLotIssueCode.ManifestConflict,
                        Message = "The zip contains both a CSV manifest and a JSON manifest. The CSV was used. The JSON could not be read."
                    });
                }

                return;
            }

            if (!string.Equals(Fingerprint(primary.Document.Parts), Fingerprint(json.Document.Parts), StringComparison.Ordinal))
            {
                issues.Add(new BidLotIssue
                {
                    Severity = BidLotIssueSeverity.Warning,
                    Code = BidLotIssueCode.ManifestConflict,
                    Message = "The zip contains both manifest.csv and manifest.json and they list different parts. manifest.csv was used."
                });
            }
        }

        private static string Fingerprint(IEnumerable<BidLotManifestPart> parts)
        {
            return string.Join("\n", parts
                .Select(part => (part.LotKey ?? "") + "|" + (part.PartNumber ?? "") + "|" + (part.Quantity?.ToString() ?? "") + "|"
                    + string.Join(";", part.Files.OrderBy(file => file, StringComparer.OrdinalIgnoreCase)))
                .OrderBy(line => line, StringComparer.OrdinalIgnoreCase));
        }

        private static bool IsFinishing(string? kind)
        {
            if (string.IsNullOrWhiteSpace(kind))
            {
                return false;
            }

            var trimmed = kind.Trim();
            return trimmed.Equals("finishing", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("finish", StringComparison.OrdinalIgnoreCase);
        }

        private static void ApplyCatalog(BidLotManifestParseResult parsed, BidLotManifestParseResult catalog, List<BidLotIssue> issues)
        {
            foreach (var row in catalog.CatalogRows)
            {
                var parts = parsed.Document.Parts
                    .Where(part => string.Equals(part.LotKey, row.LotKey, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (parts.Count == 0)
                {
                    issues.Add(new BidLotIssue
                    {
                        Severity = BidLotIssueSeverity.Warning,
                        Code = BidLotIssueCode.Catalog,
                        Row = row.Row,
                        Message = "lots.csv row \"" + row.LotKey + "\" has no parts in the manifest."
                    });
                    continue;
                }

                foreach (var part in parts)
                {
                    part.LotName ??= row.Name;
                    if (string.IsNullOrWhiteSpace(part.Process) && !string.IsNullOrWhiteSpace(row.Process))
                    {
                        part.Process = row.Process;
                    }
                }

                if (row.PartCount.HasValue && row.PartCount.Value != parts.Count)
                {
                    issues.Add(new BidLotIssue
                    {
                        Severity = BidLotIssueSeverity.Warning,
                        Code = BidLotIssueCode.Catalog,
                        Row = row.Row,
                        Message = "lots.csv says " + row.LotKey + " has " + row.PartCount.Value + " parts. The manifest has " + parts.Count + "."
                    });
                }

                var pieces = parts.Sum(part => part.Quantity ?? 0);
                if (row.PieceCount.HasValue && row.PieceCount.Value != pieces)
                {
                    issues.Add(new BidLotIssue
                    {
                        Severity = BidLotIssueSeverity.Warning,
                        Code = BidLotIssueCode.Catalog,
                        Row = row.Row,
                        Message = "lots.csv says " + row.LotKey + " has " + row.PieceCount.Value + " pieces. The manifest quantities add up to " + pieces + "."
                    });
                }

                foreach (var partNumber in row.PartNumbers)
                {
                    if (!parts.Exists(part => string.Equals(part.PartNumber, partNumber, StringComparison.OrdinalIgnoreCase)))
                    {
                        issues.Add(new BidLotIssue
                        {
                            Severity = BidLotIssueSeverity.Warning,
                            Code = BidLotIssueCode.Catalog,
                            Row = row.Row,
                            PartNumber = partNumber,
                            Message = "lots.csv lists " + partNumber + " in " + row.LotKey + " and the manifest has no such part."
                        });
                    }
                }

                parts[0].LotName ??= row.Name;
                parsed.Document.Name ??= row.Name;
                if (parsed.CatalogRows.All(existing => !string.Equals(existing.LotKey, row.LotKey, StringComparison.OrdinalIgnoreCase)))
                {
                    parsed.CatalogRows.Add(row);
                }
            }

            if (catalog.CatalogRows.Count == 0)
            {
                return;
            }

            foreach (var group in parsed.Document.Parts.GroupBy(part => part.LotKey, StringComparer.OrdinalIgnoreCase))
            {
                var row = parsed.CatalogRows.FirstOrDefault(item =>
                    string.Equals(item.LotKey, group.Key, StringComparison.OrdinalIgnoreCase));
                if (row == null)
                {
                    if (!string.IsNullOrWhiteSpace(group.Key))
                    {
                        issues.Add(new BidLotIssue
                        {
                            Severity = BidLotIssueSeverity.Warning,
                            Code = BidLotIssueCode.Catalog,
                            Message = "The manifest has lot \"" + group.Key + "\" and lots.csv has no row for it."
                        });
                    }

                    continue;
                }

                var first = group.First();
                first.LotName ??= row.Name;
            }
        }

        private static BidLotShipTo? SharedShip(IReadOnlyList<BidLotManifestPart> parts)
        {
            var ships = parts.Select(part => part.ShipTo).Where(ship => ship != null && !ship.IsEmpty).Cast<BidLotShipTo>().ToList();
            if (ships.Count == 0)
            {
                return null;
            }

            var first = ships[0];
            if (ships.All(ship => Same(ship, first)))
            {
                return new BidLotShipTo
                {
                    City = first.City,
                    State = first.State,
                    PostalCode = first.PostalCode,
                    Country = first.Country
                };
            }

            return null;
        }

        private static bool Same(BidLotShipTo left, BidLotShipTo right)
        {
            return string.Equals(left.City, right.City, StringComparison.OrdinalIgnoreCase)
                && string.Equals(left.State, right.State, StringComparison.OrdinalIgnoreCase)
                && string.Equals(left.PostalCode, right.PostalCode, StringComparison.OrdinalIgnoreCase)
                && string.Equals(left.Country, right.Country, StringComparison.OrdinalIgnoreCase);
        }

        private static BidLotIssue Error(string message)
        {
            return new BidLotIssue
            {
                Severity = BidLotIssueSeverity.Error,
                Code = BidLotIssueCode.Manifest,
                Message = message
            };
        }
    }
}
