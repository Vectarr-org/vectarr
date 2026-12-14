using System.Globalization;
using System.Text;
using System.Text.Json;
using Vectarr.Palooza.Classes.Jobs;

namespace Vectarr.Palooza.Classes.BidLots
{
    /// <summary>
    /// Parses a package manifest from CSV or JSON. Invalid rows become issues and are left out of
    /// the document. A submit with any error is rejected as a whole so a partial package is never saved.
    /// </summary>
    public static class BidLotManifestParser
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static BidLotManifestParseResult Parse(string? text, string? formatHint, bool requireParts = true)
        {
            var result = new BidLotManifestParseResult();
            if (string.IsNullOrWhiteSpace(text))
            {
                result.Issues.Add(Error(BidLotIssueCode.Manifest, null, null, "The manifest is empty."));
                return result;
            }

            if (Encoding.UTF8.GetByteCount(text) > BidLotLimits.MaxManifestBytes)
            {
                result.Issues.Add(Error(BidLotIssueCode.Manifest, null, null, "The manifest is larger than 1 MB."));
                return result;
            }

            var trimmed = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            var format = (formatHint ?? "").Trim().ToLowerInvariant();
            var looksJson = trimmed.StartsWith('{') || trimmed.StartsWith('[');
            if (format is "json" or ".json" || (format.Length == 0 && looksJson))
            {
                ParseJson(trimmed, result, requireParts);
                return result;
            }

            if (format is "csv" or ".csv" or "tsv" or ".tsv" || format.Length == 0)
            {
                ParseCsv(trimmed, result);
                return result;
            }

            result.Issues.Add(Error(BidLotIssueCode.Manifest, null, null, "The manifest must be CSV or JSON."));
            return result;
        }

        public static void ApplyDefaults(BidLotManifestDocument document, BidLotManifestDocument? defaults)
        {
            if (defaults == null)
            {
                return;
            }

            document.Name ??= Clean(defaults.Name);
            document.Notes ??= Clean(defaults.Notes);
            document.ClientReference ??= Clean(defaults.ClientReference);
            document.ShipTo = FillShip(document.ShipTo, defaults.ShipTo);
        }

        private static void ParseJson(string text, BidLotManifestParseResult result, bool requireParts)
        {
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(text);
            }
            catch (JsonException ex)
            {
                result.Issues.Add(Error(BidLotIssueCode.Manifest, null, null, "The manifest JSON could not be parsed. " + ex.Message));
                return;
            }

            using (doc)
            {
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    ReadParts(doc.RootElement, result);
                    return;
                }

                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    result.Issues.Add(Error(BidLotIssueCode.Manifest, null, null, "The manifest JSON must be an object or an array of parts."));
                    return;
                }

                var root = doc.RootElement;
                result.Document.Name = ReadString(root, "name");
                result.Document.Notes = ReadString(root, "notes", "buyerNotes");
                result.Document.ClientReference = ReadString(root, "clientReference", "clientRef");
                result.Document.ShipTo = ReadShip(root);
                if (!TryDeadline(ReadString(root, "bidDeadline", "deadline"), null, null, result, out var lotDeadline))
            {
                return;
            }

            result.Document.BidDeadline = lotDeadline;
                if (TryProperty(root, out var parts, "parts"))
                {
                    ReadParts(parts, result);
                }
                else if (TryProperty(root, out _, "partNumber", "pn", "sku"))
                {
                    ReadPart(root, null, result);
                }
                else if (requireParts)
                {
                    result.Issues.Add(Error(BidLotIssueCode.Manifest, null, null, "The manifest JSON needs a parts array."));
                }
            }
        }

        private static void ReadParts(JsonElement parts, BidLotManifestParseResult result)
        {
            if (parts.ValueKind != JsonValueKind.Array)
            {
                result.Issues.Add(Error(BidLotIssueCode.Manifest, null, null, "parts must be an array."));
                return;
            }

            var index = 0;
            foreach (var element in parts.EnumerateArray())
            {
                index++;
                if (element.ValueKind != JsonValueKind.Object)
                {
                    result.Issues.Add(Error(BidLotIssueCode.BadRow, index, null, "Each part must be a JSON object."));
                    continue;
                }

                ReadPart(element, index, result);
            }
        }

        private static void ReadPart(JsonElement element, int? row, BidLotManifestParseResult result)
        {
            var part = new BidLotManifestPart
            {
                Row = row,
                LotId = ReadString(element, "lotId"),
                LotName = ReadString(element, "lotName"),
                PartNumber = ReadString(element, "partNumber", "part", "pn", "sku"),
                PartName = ReadString(element, "partName", "name"),
                Description = ReadString(element, "description"),
                Material = ReadString(element, "material"),
                Process = ReadString(element, "process"),
                ProcessDetail = ReadString(element, "processDetail"),
                ThicknessMm = ReadString(element, "thicknessMm"),
                SizeMm = ReadString(element, "sizeMm"),
                Hands = ReadString(element, "hands"),
                FinishCode = ReadString(element, "finishCode"),
                FinishText = ReadString(element, "finishText"),
                FinishLotId = ReadString(element, "finishLotId"),
                Requirements = ReadString(element, "requirements"),
                Notes = ReadString(element, "notes", "buyerNotes"),
                ClientReference = ReadString(element, "clientReference", "clientRef", "lineId"),
                ShipTo = ReadShip(element)
            };
            if (!TryDeadline(ReadString(element, "bidDeadline", "deadline"), row, part.PartNumber, result, out var jsonDeadline))
            {
                return;
            }

            part.BidDeadline = jsonDeadline;
            part.PartName ??= part.Description;
            if (TryProperty(element, out var qtyPerCart, "qtyPerCart"))
            {
                part.QtyPerCart = ReadOptionalInt(qtyPerCart, out var qtyError);
                if (qtyError != null)
                {
                    result.Issues.Add(Error(BidLotIssueCode.BadRow, row, part.PartNumber, "qtyPerCart must be a whole number."));
                    return;
                }
            }

            if (TryProperty(element, out var fileCount, "fileCount"))
            {
                part.FileCount = ReadOptionalInt(fileCount, out _);
            }

            part.Notes = JoinNotes(part.Notes, ExtraJsonNotes(element));

            if (TryProperty(element, out var quantity, "quantity", "qty"))
            {
                part.Quantity = ReadQuantity(quantity, out var quantityError);
                if (quantityError != null)
                {
                    result.Issues.Add(Error(BidLotIssueCode.BadRow, row, part.PartNumber, quantityError));
                    return;
                }
            }

            part.Files = ReadFiles(element);
            part.ReferenceFiles = ReadFileList(element, "referenceFiles");
            if (!TryAcceptPart(part, result))
            {
                return;
            }

            result.Document.Parts.Add(part);
        }

        private static void ParseCsv(string text, BidLotManifestParseResult result)
        {
            List<(int Line, List<string> Cells)> rows;
            try
            {
                rows = ParseTable(text);
            }
            catch (FormatException ex)
            {
                result.Issues.Add(Error(BidLotIssueCode.Manifest, null, null, ex.Message));
                return;
            }

            if (rows.Count == 0)
            {
                result.Issues.Add(Error(BidLotIssueCode.Manifest, null, null, "The manifest CSV has no header."));
                return;
            }

            var header = rows[0].Cells.Select(NormalizeHeader).ToList();
            var columns = new Dictionary<string, int>(StringComparer.Ordinal);
            var extraColumns = new List<(int Index, string Header)>();
            for (var i = 0; i < header.Count; i++)
            {
                if (string.IsNullOrEmpty(header[i]))
                {
                    continue;
                }

                if (!HeaderMap.TryGetValue(header[i], out var canonical))
                {
                    extraColumns.Add((i, rows[0].Cells[i].Trim()));
                    continue;
                }

                columns.TryAdd(canonical, i);
            }

            if (!columns.ContainsKey("partNumber"))
            {
                result.Issues.Add(Error(BidLotIssueCode.Manifest, rows[0].Line, null, "The CSV header needs a partNumber column."));
                return;
            }

            if (!columns.ContainsKey("quantity"))
            {
                result.Issues.Add(Error(BidLotIssueCode.Manifest, rows[0].Line, null, "The CSV header needs a quantity column."));
                return;
            }

            for (var r = 1; r < rows.Count; r++)
            {
                var cells = rows[r].Cells;
                if (cells.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                string Cell(string name)
                {
                    if (!columns.TryGetValue(name, out var index) || index >= cells.Count)
                    {
                        return "";
                    }

                    return cells[index].Trim();
                }

                var part = new BidLotManifestPart
                {
                    Row = rows[r].Line,
                    LotId = Clean(Cell("lotId")),
                    LotName = Clean(Cell("lotName")),
                    PartNumber = Clean(Cell("partNumber")),
                    PartName = Clean(Cell("partName")),
                    Description = Clean(Cell("description")),
                    Material = Clean(Cell("material")),
                    Process = Clean(Cell("process")),
                    ProcessDetail = Clean(Cell("processDetail")),
                    ThicknessMm = Clean(Cell("thicknessMm")),
                    SizeMm = Clean(Cell("sizeMm")),
                    Hands = Clean(Cell("hands")),
                    FinishCode = Clean(Cell("finishCode")),
                    FinishText = Clean(Cell("finishText")),
                    FinishLotId = Clean(Cell("finishLotId")),
                    Requirements = Clean(Cell("requirements")),
                    Notes = Clean(Cell("notes")),
                    ClientReference = Clean(Cell("clientReference")),
                    ShipTo = ShipOrNull(Cell("city"), Cell("state"), Cell("postalCode"), Cell("country"))
                };
                part.PartName ??= part.Description;
                if (Cell("qtyPerCart").Length > 0)
                {
                    if (!int.TryParse(Cell("qtyPerCart"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var perCart))
                    {
                        result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "qtyPerCart must be a whole number."));
                        continue;
                    }

                    part.QtyPerCart = perCart;
                }

                if (Cell("fileCount").Length > 0)
                {
                    if (!int.TryParse(Cell("fileCount"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var fileCount) || fileCount < 0)
                    {
                        result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "file_count must be a whole number from 0 up."));
                        continue;
                    }

                    part.FileCount = fileCount;
                }

                part.Notes = JoinNotes(part.Notes, ExtraCsvNotes(extraColumns, cells));
                if (!TryDeadline(Cell("bidDeadline"), part.Row, part.PartNumber, result, out var deadline))
                {
                    continue;
                }

                part.BidDeadline = deadline;

                var quantityText = Cell("quantity");
                if (quantityText.Length == 0)
                {
                    result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "quantity is required."));
                    continue;
                }

                if (!int.TryParse(quantityText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity))
                {
                    result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "quantity must be a whole number."));
                    continue;
                }

                part.Quantity = quantity;
                part.Files = SplitFileList(Cell("file"));
                part.Files.AddRange(SplitFileList(Cell("files")));
                part.Files.AddRange(SplitFileList(Cell("stepFiles")));
                part.Files.AddRange(SplitFileList(Cell("dxfFiles")));
                part.Files.AddRange(SplitFileList(Cell("pdfFiles")));
                part.ReferenceFiles = SplitFileList(Cell("referenceFiles"));
                if (!TryAcceptPart(part, result))
                {
                    continue;
                }

                result.Document.Parts.Add(part);
            }
        }

        private static bool TryAcceptPart(BidLotManifestPart part, BidLotManifestParseResult result)
        {
            if (string.IsNullOrWhiteSpace(part.PartNumber))
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, null, "partNumber is required."));
                return false;
            }

            if (part.PartNumber.Length > BidLotLimits.MaxPartNumberLength)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "partNumber is longer than 80 characters."));
                return false;
            }

            if (part.Quantity is null)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "quantity is required."));
                return false;
            }

            if (part.Quantity < BidLotLimits.MinQuantity || part.Quantity > BidLotLimits.MaxQuantity)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "quantity must be from 1 to 100000."));
                return false;
            }

            if (part.PartName != null && part.PartName.Length > BidLotLimits.MaxNameLength)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "partName is longer than 200 characters."));
                return false;
            }

            if (part.Description != null && part.Description.Length > BidLotLimits.MaxDescriptionLength)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "description is longer than 2000 characters."));
                return false;
            }

            if (part.Material != null && part.Material.Length > BidLotLimits.MaxMaterialLength)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "material is longer than " + BidLotLimits.MaxMaterialLength + " characters."));
                return false;
            }

            if (part.Material != null && !IsAcceptableMaterial(part.Material))
            {
                result.Issues.Add(Error(BidLotIssueCode.BadMaterial, part.Row, part.PartNumber, "material must be letters, numbers, and ordinary punctuation."));
                return false;
            }

            if (part.Process != null && part.Process.Length > BidLotLimits.MaxProcessLength)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "process is longer than 120 characters."));
                return false;
            }

            var lengthError = TooLong("processDetail", part.ProcessDetail, BidLotLimits.MaxProcessDetailLength)
                ?? TooLong("thicknessMm", part.ThicknessMm, BidLotLimits.MaxThicknessLength)
                ?? TooLong("sizeMm", part.SizeMm, BidLotLimits.MaxSizeLength)
                ?? TooLong("hands", part.Hands, BidLotLimits.MaxHandsLength)
                ?? TooLong("finishCode", part.FinishCode, BidLotLimits.MaxFinishCodeLength)
                ?? TooLong("finishText", part.FinishText, BidLotLimits.MaxFinishLength)
                ?? TooLong("finishLotId", part.FinishLotId, BidLotLimits.MaxFinishLotIdLength);
            if (lengthError != null)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, lengthError));
                return false;
            }

            if (part.Requirements != null && part.Requirements.Length > BidLotLimits.MaxRequirementsLength)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "requirements is longer than 32000 characters."));
                return false;
            }

            if (part.Notes != null && part.Notes.Length > BidLotLimits.MaxNotesLength)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "notes is longer than 32000 characters."));
                return false;
            }

            if (part.ClientReference != null && part.ClientReference.Length > BidLotLimits.MaxClientReferenceLength)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "clientReference is longer than 120 characters."));
                return false;
            }

            var shipError = ValidateShip(part.ShipTo);
            if (shipError != null)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, shipError));
                return false;
            }

            if (!TryNormalizeFiles(part.Files, part, result, out var files))
            {
                return false;
            }

            if (!TryNormalizeFiles(part.ReferenceFiles, part, result, out var references))
            {
                return false;
            }

            part.Files = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            part.ReferenceFiles = references.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            if (result.Document.Parts.Exists(existing =>
                    string.Equals(existing.LotKey, part.LotKey, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(existing.PartNumber, part.PartNumber, StringComparison.OrdinalIgnoreCase)))
            {
                result.Issues.Add(Error(BidLotIssueCode.DuplicatePart, part.Row, part.PartNumber, "partNumber must be unique in the lot."));
                return false;
            }

            if (part.ClientReference != null && result.Document.Parts.Exists(existing =>
                    string.Equals(existing.LotKey, part.LotKey, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(existing.ClientReference, part.ClientReference, StringComparison.Ordinal)))
            {
                result.Issues.Add(Error(BidLotIssueCode.DuplicatePart, part.Row, part.PartNumber, "clientReference must be unique in the lot."));
                return false;
            }

            if (result.Document.Parts.Count >= BidLotLimits.MaxParts)
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "One upload can contain at most 2000 parts."));
                return false;
            }

            return true;
        }

        public static bool IsAcceptableMaterial(string material)
        {
            var sawToken = false;
            foreach (var ch in material)
            {
                if (char.IsLetterOrDigit(ch))
                {
                    sawToken = true;
                    continue;
                }

                if (ch is ' ' or '-' or '_' or '/' or '+' or '.' or ',' or '(' or ')' or '%' or '&' or '\'' or ':' or ';' or '=')
                {
                    continue;
                }

                return false;
            }

            return sawToken;
        }

        public static string? ValidateLotFields(BidLotManifestDocument document)
        {
            if (document.Name != null && document.Name.Length > BidLotLimits.MaxNameLength)
            {
                return "name is longer than 200 characters.";
            }

            if (document.Notes != null && document.Notes.Length > BidLotLimits.MaxNotesLength)
            {
                return "notes is longer than 32000 characters.";
            }

            if (document.ClientReference != null && document.ClientReference.Length > BidLotLimits.MaxClientReferenceLength)
            {
                return "clientReference is longer than 120 characters.";
            }

            return TooLong("kind", document.Kind, BidLotLimits.MaxKindLength)
                ?? TooLong("process", document.Process, BidLotLimits.MaxProcessLength)
                ?? TooLong("folder", document.Folder, BidLotLimits.MaxFolderLength)
                ?? ValidateShip(document.ShipTo);
        }

        /// <summary>Keeps a dry run honest: a value the database column cannot hold is an error here, not on save.</summary>
        private static string? TooLong(string field, string? value, int max)
        {
            return value != null && value.Length > max ? field + " is longer than " + max + " characters." : null;
        }

        private static string? ValidateShip(BidLotShipTo? ship)
        {
            if (ship == null || ship.IsEmpty)
            {
                return null;
            }

            if (ship.City != null && ship.City.Length > BidLotLimits.MaxCityLength)
            {
                return "city is longer than 80 characters.";
            }

            if (ship.State != null && ship.State.Length > BidLotLimits.MaxStateLength)
            {
                return "state is longer than 80 characters.";
            }

            if (ship.PostalCode != null && ship.PostalCode.Length > BidLotLimits.MaxPostalCodeLength)
            {
                return "postalCode is longer than 20 characters.";
            }

            if (ship.Country != null && ship.Country.Length > BidLotLimits.MaxCountryLength)
            {
                return "country is longer than 56 characters.";
            }

            return null;
        }

        private static BidLotShipTo? ReadShip(JsonElement element)
        {
            BidLotShipTo? nested = null;
            if (TryProperty(element, out var ship, "shipTo") && ship.ValueKind == JsonValueKind.Object)
            {
                nested = ShipOrNull(
                    ReadString(ship, "city"),
                    ReadString(ship, "state", "province"),
                    ReadString(ship, "postalCode", "postal", "zip"),
                    ReadString(ship, "country"));
            }

            var flat = ShipOrNull(
                ReadString(element, "city", "shipToCity"),
                ReadString(element, "state", "province", "shipToState"),
                ReadString(element, "postalCode", "postal", "zip", "shipToPostal", "shipToPostalCode"),
                ReadString(element, "country", "shipToCountry"));
            return FillShip(nested, flat);
        }

        private static BidLotShipTo? FillShip(BidLotShipTo? primary, BidLotShipTo? fallback)
        {
            if (primary == null || primary.IsEmpty)
            {
                return fallback == null || fallback.IsEmpty ? null : fallback;
            }

            if (fallback == null || fallback.IsEmpty)
            {
                return primary;
            }

            return new BidLotShipTo
            {
                City = primary.City ?? fallback.City,
                State = primary.State ?? fallback.State,
                PostalCode = primary.PostalCode ?? fallback.PostalCode,
                Country = primary.Country ?? fallback.Country
            };
        }

        private static BidLotShipTo? ShipOrNull(string? city, string? state, string? postal, string? country)
        {
            var ship = new BidLotShipTo
            {
                City = Clean(city),
                State = Clean(state),
                PostalCode = Clean(postal),
                Country = Clean(country)
            };
            return ship.IsEmpty ? null : ship;
        }

        private static List<string> ReadFiles(JsonElement element)
        {
            var files = new List<string>();
            foreach (var name in new[] { "file", "fileName", "files", "fileNames", "stepFiles", "dxfFiles", "pdfFiles" })
            {
                if (TryProperty(element, out var value, name))
                {
                    files.AddRange(ReadFileValue(value));
                }
            }

            return files;
        }

        private static List<string> ReadFileList(JsonElement element, string name)
        {
            return TryProperty(element, out var value, name) ? ReadFileValue(value).ToList() : [];
        }

        private static IEnumerable<string> ReadFileValue(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.String)
            {
                return SplitFileList(element.GetString());
            }

            if (element.ValueKind == JsonValueKind.Array)
            {
                return element.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .SelectMany(item => SplitFileList(item.GetString()));
            }

            return [];
        }

        private static List<string> SplitFileList(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return [];
            }

            return text.Split([';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(part => part.Length > 0)
                .ToList();
        }

        private static int? ReadQuantity(JsonElement element, out string? error)
        {
            error = null;
            if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number))
            {
                return number;
            }

            if (element.ValueKind == JsonValueKind.String
                && int.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            {
                return parsed;
            }

            error = "quantity must be a whole number.";
            return null;
        }

        private static bool TryProperty(JsonElement element, out JsonElement value, params string[] names)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var name in names)
                {
                    var wanted = NormalizeKey(name);
                    foreach (var property in element.EnumerateObject())
                    {
                        if (NormalizeKey(property.Name) == wanted)
                        {
                            value = property.Value;
                            return true;
                        }
                    }
                }
            }

            value = default;
            return false;
        }

        private static string? ReadString(JsonElement element, params string[] names)
        {
            if (!TryProperty(element, out var value, names) || value.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            return Clean(value.GetString());
        }

        public static string? Clean(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var trimmed = value.Trim();
            return trimmed.Length == 0 ? null : trimmed;
        }

        public static string? SafeFileName(string? value)
        {
            var relative = SafeRelativePath(value);
            if (relative == null || relative.Contains('/'))
            {
                return null;
            }

            return relative;
        }

        /// <summary>
        /// A zip-relative path. Slashes are allowed. Parent segments and absolute paths are not.
        /// </summary>
        public static string? SafeRelativePath(string? value)
        {
            var cleaned = Clean(value);
            if (cleaned == null)
            {
                return null;
            }

            var normalized = cleaned.Replace('\\', '/');
            while (normalized.StartsWith("./", StringComparison.Ordinal))
            {
                normalized = normalized[2..];
            }

            if (normalized.StartsWith('/') || normalized.Contains(':', StringComparison.Ordinal))
            {
                return null;
            }

            var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0 || segments.Any(segment => segment is "." or ".."))
            {
                return null;
            }

            var path = string.Join('/', segments);
            if (path.Length > BidLotLimits.MaxRelativePathLength)
            {
                return null;
            }

            var fileName = segments[^1];
            if (fileName.Length > BidLotLimits.MaxFileNameLength)
            {
                return null;
            }

            return path;
        }

        private static BidLotIssue Error(string code, int? row, string? partNumber, string message)
        {
            return new BidLotIssue
            {
                Severity = BidLotIssueSeverity.Error,
                Code = code,
                Row = row,
                PartNumber = partNumber,
                Message = message
            };
        }

        public static BidLotManifestParseResult ParseCatalog(string? text)
        {
            var result = new BidLotManifestParseResult();
            if (string.IsNullOrWhiteSpace(text))
            {
                return result;
            }

            List<(int Line, List<string> Cells)> rows;
            try
            {
                rows = ParseTable(text.TrimStart('\uFEFF'));
            }
            catch (FormatException ex)
            {
                result.Issues.Add(Error(BidLotIssueCode.Catalog, null, null, ex.Message));
                return result;
            }

            if (rows.Count == 0)
            {
                result.Issues.Add(Error(BidLotIssueCode.Catalog, null, null, "lots.csv has no header."));
                return result;
            }

            var header = rows[0].Cells.Select(NormalizeHeader).ToList();
            var columns = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < header.Count; i++)
            {
                if (CatalogHeaderMap.TryGetValue(header[i], out var canonical))
                {
                    columns.TryAdd(canonical, i);
                }
            }

            if (!columns.ContainsKey("lotId") && !columns.ContainsKey("lotName"))
            {
                result.Issues.Add(Error(BidLotIssueCode.Catalog, rows[0].Line, null, "lots.csv needs a lot_id or lot_name column."));
                return result;
            }

            for (var r = 1; r < rows.Count; r++)
            {
                var cells = rows[r].Cells;
                if (cells.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                string Cell(string name)
                {
                    if (!columns.TryGetValue(name, out var index) || index >= cells.Count)
                    {
                        return "";
                    }

                    return cells[index].Trim();
                }

                var row = new BidLotCatalogRow
                {
                    Row = rows[r].Line,
                    LotId = Clean(Cell("lotId")),
                    Name = Clean(Cell("lotName")),
                    Kind = Clean(Cell("kind")),
                    Process = Clean(Cell("process")),
                    Folder = Clean(Cell("folder")),
                    PartNumbers = SplitFileList(Cell("parts")),
                    ReferenceFiles = SplitFileList(Cell("referenceFiles"))
                        .Select(SafeRelativePath)
                        .Where(path => path != null)
                        .Select(path => path!)
                        .ToList()
                };
                if (int.TryParse(Cell("partCount"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var partCount))
                {
                    row.PartCount = partCount;
                }

                if (int.TryParse(Cell("pieceCount"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var pieceCount))
                {
                    row.PieceCount = pieceCount;
                }

                if (string.IsNullOrWhiteSpace(row.LotKey))
                {
                    result.Issues.Add(Error(BidLotIssueCode.Catalog, row.Row, null, "A lots.csv row needs a lot_id or lot_name."));
                    continue;
                }

                result.CatalogRows.Add(row);
            }

            return result;
        }

        private static readonly Dictionary<string, string> CatalogHeaderMap = new(StringComparer.Ordinal)
        {
            ["lotid"] = "lotId",
            ["lotname"] = "lotName",
            ["kind"] = "kind",
            ["process"] = "process",
            ["partcount"] = "partCount",
            ["piececount"] = "pieceCount",
            ["parts"] = "parts",
            ["folder"] = "folder",
            ["referencefiles"] = "referenceFiles"
        };

        private static bool TryNormalizeFiles(List<string> input, BidLotManifestPart part, BidLotManifestParseResult result, out List<string> files)
        {
            files = [];
            foreach (var file in input)
            {
                var safe = SafeRelativePath(file);
                if (safe == null)
                {
                    result.Issues.Add(Error(BidLotIssueCode.BadRow, part.Row, part.PartNumber, "File \"" + file + "\" is not a safe relative path."));
                    return false;
                }

                if (!BidLotFileTypes.IsAllowed(safe))
                {
                    result.Issues.Add(Error(BidLotIssueCode.BadExtension, part.Row, part.PartNumber, "\"" + safe + "\" is not a STEP, STP, IGES, STL, DXF, or PDF file."));
                    result.Issues[^1].File = safe;
                    return false;
                }

                files.Add(safe);
            }

            return true;
        }

        private static bool TryDeadline(string? text, int? row, string? partNumber, BidLotManifestParseResult result, out DateTime? utc)
        {
            if (!BidDeadline.TryParse(text, out utc, out var error))
            {
                result.Issues.Add(Error(BidLotIssueCode.BadRow, row, partNumber, error!));
                return false;
            }

            return true;
        }

        private static string? JoinNotes(string? notes, string? extra)
        {
            if (string.IsNullOrWhiteSpace(extra))
            {
                return notes;
            }

            return string.IsNullOrWhiteSpace(notes) ? extra : notes + "\n" + extra;
        }

        private static string? ExtraCsvNotes(List<(int Index, string Header)> extras, List<string> cells)
        {
            var lines = new List<string>();
            foreach (var (index, header) in extras)
            {
                if (string.IsNullOrWhiteSpace(header) || index >= cells.Count)
                {
                    continue;
                }

                var value = cells[index].Trim();
                if (value.Length == 0)
                {
                    continue;
                }

                lines.Add(header + ": " + value);
            }

            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        private static readonly HashSet<string> KnownPartKeys = new(StringComparer.Ordinal)
        {
            "partnumber", "part", "pn", "sku", "partname", "name", "description", "quantity", "qty",
            "material", "process", "processdetail", "notes", "buyernotes", "note", "clientreference", "clientref", "lineid",
            "shipto", "city", "state", "province", "postalcode", "postal", "zip", "country",
            "shiptocity", "shiptostate", "shiptopostal", "shiptopostalcode", "shiptocountry", "shiptozip",
            "file", "filename", "files", "filenames", "cadfile", "cad", "stepfiles", "dxffiles", "pdffiles", "referencefiles",
            "lotid", "lotname", "thicknessmm", "sizemm", "hands", "finishcode", "finishtext", "finishlotid",
            "qtypercart", "requirements", "filecount"
        };

        private static string? ExtraJsonNotes(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var lines = new List<string>();
            foreach (var property in element.EnumerateObject())
            {
                if (KnownPartKeys.Contains(NormalizeKey(property.Name)))
                {
                    continue;
                }

                if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    continue;
                }

                var text = property.Value.ToString().Trim();
                if (text.Length == 0)
                {
                    continue;
                }

                lines.Add(property.Name + ": " + text);
            }

            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        private static int? ReadOptionalInt(JsonElement element, out string? error)
        {
            if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                error = null;
                return null;
            }

            if (element.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(element.GetString()))
            {
                error = null;
                return null;
            }

            return ReadQuantity(element, out error);
        }

        private static string NormalizeKey(string value)
        {
            return NormalizeHeader(value);
        }

        private static string NormalizeHeader(string header)
        {
            var builder = new StringBuilder(header.Length);
            foreach (var ch in header.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch))
                {
                    builder.Append(ch);
                }
            }

            return builder.ToString();
        }

        private static readonly Dictionary<string, string> HeaderMap = new(StringComparer.Ordinal)
        {
            ["partnumber"] = "partNumber",
            ["partno"] = "partNumber",
            ["part"] = "partNumber",
            ["pn"] = "partNumber",
            ["sku"] = "partNumber",
            ["partname"] = "partName",
            ["name"] = "partName",
            ["description"] = "description",
            ["quantity"] = "quantity",
            ["qty"] = "quantity",
            ["pilotquantity"] = "quantity",
            ["pilotqty"] = "quantity",
            ["material"] = "material",
            ["process"] = "process",
            ["manufacturingprocess"] = "process",
            ["notes"] = "notes",
            ["note"] = "notes",
            ["buyernotes"] = "notes",
            ["file"] = "file",
            ["filename"] = "file",
            ["cadfile"] = "file",
            ["cad"] = "file",
            ["files"] = "files",
            ["filenames"] = "files",
            ["city"] = "city",
            ["state"] = "state",
            ["province"] = "state",
            ["postalcode"] = "postalCode",
            ["postal"] = "postalCode",
            ["zip"] = "postalCode",
            ["zipcode"] = "postalCode",
            ["country"] = "country",
            ["clientreference"] = "clientReference",
            ["clientref"] = "clientReference",
            ["lineid"] = "clientReference",
            ["lotid"] = "lotId",
            ["lotname"] = "lotName",
            ["processdetail"] = "processDetail",
            ["thicknessmm"] = "thicknessMm",
            ["sizemm"] = "sizeMm",
            ["hands"] = "hands",
            ["finishcode"] = "finishCode",
            ["finishtext"] = "finishText",
            ["finishlotid"] = "finishLotId",
            ["qtypercart"] = "qtyPerCart",
            ["requirements"] = "requirements",
            ["stepfiles"] = "stepFiles",
            ["dxffiles"] = "dxfFiles",
            ["pdffiles"] = "pdfFiles",
            ["filecount"] = "fileCount",
            ["referencefiles"] = "referenceFiles",
            ["shiptocity"] = "city",
            ["shiptostate"] = "state",
            ["shiptopostal"] = "postalCode",
            ["shiptopostalcode"] = "postalCode",
            ["shiptocountry"] = "country",
            ["shiptozip"] = "postalCode",
            ["biddeadline"] = "bidDeadline",
            ["deadline"] = "bidDeadline"
        };

        private static List<(int Line, List<string> Cells)> ParseTable(string text)
        {
            var delimiter = text.Split('\n', 2)[0].Contains('\t') && !text.Split('\n', 2)[0].Contains(',')
                ? '\t'
                : ',';
            var rows = new List<(int, List<string>)>();
            var row = new List<string>();
            var field = new StringBuilder();
            var inQuotes = false;
            var line = 1;
            var rowStart = 1;

            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        if (ch == '\n')
                        {
                            line++;
                        }

                        field.Append(ch);
                    }

                    continue;
                }

                if (ch == '"')
                {
                    inQuotes = true;
                }
                else if (ch == delimiter)
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (ch == '\n')
                {
                    row.Add(field.ToString());
                    field.Clear();
                    rows.Add((rowStart, row));
                    row = [];
                    line++;
                    rowStart = line;
                }
                else if (ch != '\r')
                {
                    field.Append(ch);
                }
            }

            if (inQuotes)
            {
                throw new FormatException("The CSV has an unterminated quoted value.");
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                rows.Add((rowStart, row));
            }

            return rows;
        }
    }
}
