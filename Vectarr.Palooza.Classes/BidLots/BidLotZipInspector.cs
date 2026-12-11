using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Vectarr.Palooza.Classes.BidLots
{
    public sealed class BidLotZipFile
    {
        public string RelativePath { get; set; } = "";
        public string FileName { get; set; } = "";
        public long Length { get; set; }
        public string Sha256 { get; set; } = "";
    }

    public sealed class BidLotZipInspection
    {
        public string? ManifestText { get; set; }
        public string? ManifestFormat { get; set; }
        public string? ManifestName { get; set; }
        /// <summary>Set when a JSON parts manifest is also present. CSV is preferred.</summary>
        public string? AlternateManifestText { get; set; }
        public string? AlternateManifestName { get; set; }
        public string? LotsCatalogText { get; set; }
        public string? LotJsonText { get; set; }
        public List<BidLotZipFile> Files { get; set; } = [];
        public List<BidLotIssue> Issues { get; set; } = [];
    }

    /// <summary>
    /// Reads a bid-lot zip without writing the entry paths to disk. Matching uses the file name only.
    /// </summary>
    public static class BidLotZipInspector
    {
        private static readonly string[] CsvManifestNames = ["manifest.csv", "parts.csv", "bid-lot.csv", "bom.csv"];
        private static readonly string[] JsonManifestNames = ["manifest.json", "bid-lot.json"];

        public static BidLotZipInspection Read(Stream stream)
        {
            var inspection = new BidLotZipInspection();
            if (stream == null || !stream.CanRead)
            {
                inspection.Issues.Add(Archive("The zip archive could not be read."));
                return inspection;
            }

            ZipArchive archive;
            try
            {
                archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            }
            catch (InvalidDataException)
            {
                inspection.Issues.Add(Archive("The upload is not a valid zip archive."));
                return inspection;
            }

            using (archive)
            {
                if (archive.Entries.Count > BidLotLimits.MaxEntries)
                {
                    inspection.Issues.Add(Archive("The zip has more than " + BidLotLimits.MaxEntries + " entries."));
                    return inspection;
                }

                long declared = 0;
                foreach (var entry in archive.Entries)
                {
                    if (entry.Length < 0)
                    {
                        inspection.Issues.Add(Archive("The zip entry \"" + entry.FullName + "\" has an invalid size."));
                        return inspection;
                    }

                    declared += entry.Length;
                    if (declared > BidLotLimits.MaxUncompressedBytes)
                    {
                        inspection.Issues.Add(Archive("The uncompressed zip is larger than 500 MB."));
                        return inspection;
                    }
                }

                var textEntries = archive.Entries.Where(item => !IsSkippable(item) && RelativePathOf(item) != null).ToList();
                var lotsEntry = textEntries.FirstOrDefault(item =>
                    string.Equals(Path.GetFileName(RelativePathOf(item)), "lots.csv", StringComparison.OrdinalIgnoreCase));
                if (lotsEntry != null)
                {
                    if (!TryReadText(lotsEntry, out var lotsText, out var lotsError))
                    {
                        inspection.Issues.Add(Unreadable("lots.csv", lotsError!));
                        return inspection;
                    }

                    inspection.LotsCatalogText = lotsText;
                }

                var csvEntry = FindNamed(textEntries, CsvManifestNames);
                var jsonEntry = FindNamed(textEntries, JsonManifestNames);
                ZipArchiveEntry? manifestEntry = csvEntry ?? jsonEntry;
                string? manifestName = manifestEntry == null ? null : Path.GetFileName(RelativePathOf(manifestEntry));
                if (csvEntry != null && jsonEntry != null)
                {
                    manifestEntry = csvEntry;
                    manifestName = Path.GetFileName(RelativePathOf(csvEntry));
                    if (!TryReadText(jsonEntry, out var jsonText, out var jsonError))
                    {
                        inspection.Issues.Add(Unreadable(Path.GetFileName(RelativePathOf(jsonEntry)) ?? jsonEntry.FullName, jsonError!));
                    }
                    else
                    {
                        inspection.AlternateManifestText = jsonText;
                        inspection.AlternateManifestName = Path.GetFileName(RelativePathOf(jsonEntry));
                    }
                }

                if (manifestEntry == null)
                {
                    var csvs = textEntries.Where(item =>
                    {
                        var name = Path.GetFileName(RelativePathOf(item)) ?? "";
                        if (name.Equals("lots.csv", StringComparison.OrdinalIgnoreCase) || name.Equals("lot.json", StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }

                        var extension = Path.GetExtension(name);
                        return extension.Equals(".csv", StringComparison.OrdinalIgnoreCase)
                            || extension.Equals(".json", StringComparison.OrdinalIgnoreCase);
                    }).ToList();
                    if (csvs.Count == 1)
                    {
                        manifestEntry = csvs[0];
                        manifestName = Path.GetFileName(RelativePathOf(manifestEntry));
                    }
                    else if (csvs.Count > 1)
                    {
                        inspection.Issues.Add(Archive("The zip contains more than one manifest. Name the parts file manifest.csv or parts.csv."));
                        return inspection;
                    }
                }

                if (manifestEntry != null && manifestName != null)
                {
                    if (!TryReadText(manifestEntry, out var text, out var error))
                    {
                        inspection.Issues.Add(Unreadable(manifestName, error!));
                        return inspection;
                    }

                    inspection.ManifestText = text;
                    inspection.ManifestName = manifestName;
                    inspection.ManifestFormat = Path.GetExtension(manifestName).TrimStart('.').ToLowerInvariant();
                }

                var lotEntry = archive.Entries.FirstOrDefault(item =>
                    !IsSkippable(item) && string.Equals(Path.GetFileName(RelativePathOf(item) ?? ""), "lot.json", StringComparison.OrdinalIgnoreCase));
                if (lotEntry != null && !string.Equals(manifestName, "lot.json", StringComparison.OrdinalIgnoreCase))
                {
                    if (!TryReadText(lotEntry, out var lotText, out var error))
                    {
                        inspection.Issues.Add(Unreadable("lot.json", error!));
                        return inspection;
                    }

                    inspection.LotJsonText = lotText;
                }

                foreach (var entry in archive.Entries)
                {
                    if (IsSkippable(entry))
                    {
                        continue;
                    }

                    var name = RelativePathOf(entry);
                    if (name == null)
                    {
                        inspection.Issues.Add(Archive("Zip entry \"" + entry.FullName + "\" is not a safe relative path."));
                        continue;
                    }

                    var baseName = Path.GetFileName(name);
                    if (manifestName != null && string.Equals(baseName, manifestName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (inspection.AlternateManifestName != null
                        && string.Equals(baseName, inspection.AlternateManifestName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (baseName.Equals("lots.csv", StringComparison.OrdinalIgnoreCase)
                        || baseName.Equals("lot.json", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!TryHash(entry, out var hash, out var length, out var error))
                    {
                        inspection.Issues.Add(Unreadable(name, error!));
                        continue;
                    }

                    inspection.Files.Add(new BidLotZipFile
                    {
                        RelativePath = name,
                        FileName = Path.GetFileName(name),
                        Length = length,
                        Sha256 = hash
                    });
                }
            }

            if (inspection.ManifestText == null)
            {
                inspection.Issues.Add(Archive("The zip needs a parts manifest (manifest.csv, parts.csv, or manifest.json) and may include lots.csv."));
            }

            return inspection;
        }

        /// <summary>
        /// Copies one named entry into the destination. The archive stream must be readable from the start.
        /// </summary>
        public static bool TryCopyEntry(Stream zipStream, string fileName, Stream destination, out string? error)
        {
            error = null;
            ZipArchive archive;
            try
            {
                if (zipStream.CanSeek)
                {
                    zipStream.Position = 0;
                }

                archive = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true);
            }
            catch (InvalidDataException)
            {
                error = "The upload is not a valid zip archive.";
                return false;
            }

            using (archive)
            {
                var entry = archive.Entries.FirstOrDefault(item =>
                    string.Equals(RelativePathOf(item), fileName, StringComparison.OrdinalIgnoreCase));
                if (entry == null)
                {
                    error = "\"" + fileName + "\" is no longer in the zip.";
                    return false;
                }

                using var input = entry.Open();
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > BidLotLimits.MaxFileBytes)
                    {
                        error = "\"" + fileName + "\" is larger than 150 MB.";
                        return false;
                    }

                    destination.Write(buffer, 0, read);
                }
            }

            return true;
        }

        private static bool TryReadText(ZipArchiveEntry entry, out string? text, out string? error)
        {
            text = null;
            error = null;
            if (entry.Length > BidLotLimits.MaxManifestBytes)
            {
                error = "\"" + entry.FullName + "\" is larger than 1 MB.";
                return false;
            }

            try
            {
                using var input = entry.Open();
                using var memory = new MemoryStream();
                if (!CopyLimited(input, memory, BidLotLimits.MaxManifestBytes, out error))
                {
                    return false;
                }

                text = Encoding.UTF8.GetString(memory.ToArray());
                return true;
            }
            catch (InvalidDataException)
            {
                error = "\"" + entry.FullName + "\" could not be read. The entry may be encrypted or corrupt.";
                return false;
            }
        }

        private static bool TryHash(ZipArchiveEntry entry, out string hash, out long length, out string? error)
        {
            hash = "";
            length = 0;
            error = null;
            try
            {
                using var input = entry.Open();
                using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    length += read;
                    if (length > BidLotLimits.MaxFileBytes)
                    {
                        error = "\"" + entry.FullName + "\" is larger than 150 MB.";
                        return false;
                    }

                    sha.AppendData(buffer, 0, read);
                }

                hash = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
                return true;
            }
            catch (InvalidDataException)
            {
                error = "\"" + entry.FullName + "\" could not be read. The entry may be encrypted or corrupt.";
                return false;
            }
        }

        private static bool CopyLimited(Stream input, Stream output, int maxBytes, out string? error)
        {
            error = null;
            var buffer = new byte[81920];
            var total = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > maxBytes)
                {
                    error = "A manifest entry is larger than 1 MB.";
                    return false;
                }

                output.Write(buffer, 0, read);
            }

            return true;
        }

        private static ZipArchiveEntry? FindNamed(IEnumerable<ZipArchiveEntry> entries, IReadOnlyList<string> names)
        {
            foreach (var candidate in names)
            {
                var entry = entries.FirstOrDefault(item =>
                    string.Equals(Path.GetFileName(RelativePathOf(item)), candidate, StringComparison.OrdinalIgnoreCase));
                if (entry != null)
                {
                    return entry;
                }
            }

            return null;
        }

        private static bool IsSkippable(ZipArchiveEntry entry)
        {
            if (string.IsNullOrEmpty(entry.Name) || entry.FullName.EndsWith('/'))
            {
                return true;
            }

            var full = entry.FullName.Replace('\\', '/');
            var name = Path.GetFileName(full);
            if (name.Equals(".DS_Store", StringComparison.OrdinalIgnoreCase) || name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return full.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase)
                || full.Contains("/__MACOSX/", StringComparison.OrdinalIgnoreCase);
        }

        private static string? RelativePathOf(ZipArchiveEntry entry)
        {
            var full = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (full.Contains("../", StringComparison.Ordinal) || full.EndsWith("/..", StringComparison.Ordinal) || full == "..")
            {
                return null;
            }

            return BidLotManifestParser.SafeRelativePath(full);
        }

        private static BidLotIssue Archive(string message)
        {
            return new BidLotIssue
            {
                Severity = BidLotIssueSeverity.Error,
                Code = BidLotIssueCode.Archive,
                Message = message
            };
        }

        private static BidLotIssue Unreadable(string file, string message)
        {
            return new BidLotIssue
            {
                Severity = BidLotIssueSeverity.Error,
                Code = BidLotIssueCode.Unreadable,
                File = file,
                Message = message
            };
        }
    }
}
