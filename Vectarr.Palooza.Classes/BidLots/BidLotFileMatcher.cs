namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Matches uploaded files to manifest parts. An explicit path matches the zip path, or a unique file name.
    /// When a part lists no files, every unused file whose name without the last extension equals the part number is attached.
    /// </summary>
    public static class BidLotFileMatcher
    {
        public static BidLotMatchResult Match(IReadOnlyList<BidLotManifestPart> parts, IReadOnlyList<BidLotIncomingFile> files)
        {
            var result = new BidLotMatchResult();
            var available = new List<BidLotIncomingFile>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var file in files)
            {
                var relative = BidLotManifestParser.SafeRelativePath(file.RelativePath.Length > 0 ? file.RelativePath : file.FileName);
                if (relative == null)
                {
                    result.Issues.Add(Issue(BidLotIssueSeverity.Error, BidLotIssueCode.Archive, null, null, file.RelativePath,
                        "\"" + file.RelativePath + "\" is not a safe relative path."));
                    continue;
                }

                if (!seen.Add(relative))
                {
                    result.Issues.Add(Issue(BidLotIssueSeverity.Error, BidLotIssueCode.DuplicateFile, null, null, relative,
                        "Two files are named \"" + relative + "\". Paths in one upload must be unique."));
                    continue;
                }

                if (file.Length <= 0)
                {
                    result.Issues.Add(Issue(BidLotIssueSeverity.Error, BidLotIssueCode.EmptyFile, null, null, relative,
                        "\"" + relative + "\" is empty."));
                    continue;
                }

                if (file.Length > BidLotLimits.MaxFileBytes)
                {
                    result.Issues.Add(Issue(BidLotIssueSeverity.Error, BidLotIssueCode.Archive, null, null, relative,
                        "\"" + relative + "\" is larger than 150 MB."));
                    continue;
                }

                if (!BidLotFileTypes.IsAllowed(relative))
                {
                    if (BidLotFileTypes.IsIgnoredCompanion(relative))
                    {
                        result.Issues.Add(Issue(BidLotIssueSeverity.Warning, BidLotIssueCode.IgnoredFile, null, null, relative,
                            "\"" + relative + "\" is not a part file and was ignored."));
                    }
                    else
                    {
                        result.Issues.Add(Issue(BidLotIssueSeverity.Error, BidLotIssueCode.BadExtension, null, null, relative,
                            "\"" + relative + "\" is not a STEP, STP, IGES, STL, DXF, or PDF file."));
                    }

                    continue;
                }

                available.Add(new BidLotIncomingFile
                {
                    RelativePath = relative,
                    FileName = Path.GetFileName(relative),
                    Length = file.Length,
                    Sha256 = file.Sha256
                });
            }

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in parts)
            {
                var match = new BidLotPartMatch { Part = part };
                var requested = part.Files.Concat(part.ReferenceFiles).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (requested.Count > 0)
                {
                    foreach (var name in requested)
                    {
                        if (!TryTake(available, used, name, out var found, out var ambiguous))
                        {
                            if (ambiguous)
                            {
                                result.Issues.Add(Issue(BidLotIssueSeverity.Error, BidLotIssueCode.AmbiguousFile, part.Row, part.PartNumber, name,
                                    "More than one file is named \"" + Path.GetFileName(name) + "\". Use the relative path."));
                            }
                            else
                            {
                                result.Issues.Add(Issue(BidLotIssueSeverity.Error, BidLotIssueCode.MissingFile, part.Row, part.PartNumber, name,
                                    "Manifest names \"" + name + "\" and that file was not uploaded."));
                            }

                            continue;
                        }

                        match.Files.Add(found);
                    }
                }
                else if (!string.IsNullOrWhiteSpace(part.PartNumber))
                {
                    foreach (var file in available)
                    {
                        if (used.Contains(file.RelativePath))
                        {
                            continue;
                        }

                        if (string.Equals(BidLotFileTypes.Stem(file.FileName), part.PartNumber, StringComparison.OrdinalIgnoreCase))
                        {
                            match.Files.Add(file);
                            used.Add(file.RelativePath);
                        }
                    }
                }

                if (match.Files.Count == 0)
                {
                    result.Issues.Add(Issue(BidLotIssueSeverity.Warning, BidLotIssueCode.NoFile, part.Row, part.PartNumber, null,
                        "No file was attached to " + part.PartNumber + ". You can upload files later."));
                }
                else if (part.FileCount.HasValue && part.FileCount.Value != match.Files.Count)
                {
                    result.Issues.Add(Issue(BidLotIssueSeverity.Warning, BidLotIssueCode.Manifest, part.Row, part.PartNumber, null,
                        "file_count is " + part.FileCount.Value + " but " + match.Files.Count + " file"
                        + (match.Files.Count == 1 ? "" : "s") + " matched."));
                }

                result.Parts.Add(match);
            }

            foreach (var file in available)
            {
                if (used.Contains(file.RelativePath))
                {
                    continue;
                }

                result.Issues.Add(Issue(BidLotIssueSeverity.Warning, BidLotIssueCode.UnmatchedFile, null, null, file.RelativePath,
                    "No manifest row matched \"" + file.RelativePath + "\"."));
            }

            return result;
        }

        private static bool TryTake(List<BidLotIncomingFile> available, HashSet<string> used, string requested, out BidLotIncomingFile found, out bool ambiguous)
        {
            found = null!;
            ambiguous = false;
            var exact = available.FirstOrDefault(file =>
                !used.Contains(file.RelativePath)
                && string.Equals(file.RelativePath, requested, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                found = exact;
                used.Add(exact.RelativePath);
                return true;
            }

            var requestedName = Path.GetFileName(requested.Replace('\\', '/'));
            var byName = available.Where(file =>
                !used.Contains(file.RelativePath)
                && string.Equals(file.FileName, requestedName, StringComparison.OrdinalIgnoreCase)).ToList();
            if (byName.Count == 1)
            {
                found = byName[0];
                used.Add(found.RelativePath);
                return true;
            }

            if (byName.Count > 1)
            {
                ambiguous = true;
            }

            return false;
        }

        private static BidLotIssue Issue(string severity, string code, int? row, string? partNumber, string? file, string message)
        {
            return new BidLotIssue
            {
                Severity = severity,
                Code = code,
                Row = row,
                PartNumber = partNumber,
                File = file,
                Message = message
            };
        }
    }
}
