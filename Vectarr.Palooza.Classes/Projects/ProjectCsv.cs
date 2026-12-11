using System.Globalization;
using Vectarr.Palooza.CoreClasses.Enums;

namespace Vectarr.Palooza.Classes.Projects
{
    public sealed class ProjectCsvIssue
    {
        public int Row { get; init; }
        public string Message { get; init; } = "";
    }

    public sealed class ProjectCsvRow
    {
        public int RowNumber { get; init; }
        public string PartNumber { get; init; } = "";
        public string? Description { get; init; }
        public ProjectLineKind? Kind { get; init; }
        public int? Quantity { get; init; }
        public string? OptionLabel { get; init; }
        public ProjectLineStatus? Status { get; init; }
        public string? CustomerNeed { get; init; }
        public string? Supplier { get; init; }
        public decimal? UnitCost { get; init; }
        public bool UnitCostProvided { get; init; }
        public ProjectCostCurrency? CostCurrency { get; init; }
        public string? LeadTime { get; init; }
        public string? Shipping { get; init; }
        public string? FileLink { get; init; }
    }

    public sealed class ProjectCsvParseResult
    {
        public List<ProjectCsvRow> Rows { get; } = new();
        public List<ProjectCsvIssue> Issues { get; } = new();
    }

    /// <summary>
    /// CSV (or tab-separated) import. Blank cells do not clear stored values.
    /// Canonical header: partNumber,description,kind,qty,optionLabel,status,customerNeed,supplier,unitCost,costCurrency,leadTime,shipping,fileLink
    /// </summary>
    public static class ProjectCsv
    {
        public const string CanonicalHeader =
            "partNumber,description,kind,qty,optionLabel,status,customerNeed,supplier,unitCost,costCurrency,leadTime,shipping,fileLink";

        public const int MaxRows = 5000;
        public const int MaxCellLength = 4000;

        public static ProjectCsvParseResult Parse(string? text)
        {
            var result = new ProjectCsvParseResult();
            var source = (text ?? "").Replace("\uFEFF", "", StringComparison.Ordinal).Trim();
            if (source.Length == 0)
            {
                result.Issues.Add(new ProjectCsvIssue { Row = 1, Message = "The file is empty. Expected a header row: " + CanonicalHeader });
                return result;
            }

            var delimiter = DetectDelimiter(source);
            var grid = ParseGrid(source, delimiter);
            if (grid.Count == 0)
            {
                result.Issues.Add(new ProjectCsvIssue { Row = 1, Message = "The file is empty. Expected a header row: " + CanonicalHeader });
                return result;
            }

            var columns = grid[0].Select(MapHeader).ToList();
            if (!columns.Any(c => c != null))
            {
                result.Issues.Add(new ProjectCsvIssue { Row = 1, Message = "Add a header row. Expected columns: " + CanonicalHeader });
                return result;
            }

            if (!columns.Contains("partNumber"))
            {
                result.Issues.Add(new ProjectCsvIssue { Row = 1, Message = "The header needs a partNumber column." });
                return result;
            }

            if (grid.Count - 1 > MaxRows)
            {
                result.Issues.Add(new ProjectCsvIssue { Row = 1, Message = "A CSV can contain at most " + MaxRows + " part rows." });
                return result;
            }

            for (var i = 1; i < grid.Count; i++)
            {
                var cells = grid[i];
                var rowNumber = i + 1;
                if (cells.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                var record = new Dictionary<string, string>(StringComparer.Ordinal);
                for (var c = 0; c < columns.Count && c < cells.Count; c++)
                {
                    var key = columns[c];
                    if (key != null)
                    {
                        record[key] = cells[c];
                    }
                }

                if (TryReadRow(rowNumber, record, out var row, out var issue))
                {
                    result.Rows.Add(row!);
                }
                else if (issue != null)
                {
                    result.Issues.Add(issue);
                }
            }

            if (result.Rows.Count == 0 && result.Issues.Count == 0)
            {
                result.Issues.Add(new ProjectCsvIssue { Row = 1, Message = "The table has a header but no part rows." });
            }

            return result;
        }

        private static bool TryReadRow(int rowNumber, Dictionary<string, string> record, out ProjectCsvRow? row, out ProjectCsvIssue? issue)
        {
            row = null;
            issue = null;
            var partNumber = Cell(record, "partNumber");
            if (string.IsNullOrEmpty(partNumber))
            {
                issue = new ProjectCsvIssue { Row = rowNumber, Message = "Enter a part number." };
                return false;
            }

            if (partNumber.Length > 128)
            {
                issue = new ProjectCsvIssue { Row = rowNumber, Message = "Part number must be 128 characters or fewer." };
                return false;
            }

            int? quantity = null;
            if (record.TryGetValue("qty", out var qtyText) && !string.IsNullOrWhiteSpace(qtyText))
            {
                var cleaned = qtyText.Trim().Replace(",", "", StringComparison.Ordinal);
                if (!int.TryParse(cleaned, NumberStyles.None, CultureInfo.InvariantCulture, out var qty)
                    || qty < 1
                    || qty > ProjectPricing.MaxPilotQuantity)
                {
                    issue = new ProjectCsvIssue { Row = rowNumber, Message = "Quantity must be a whole number greater than zero." };
                    return false;
                }

                quantity = qty;
            }

            ProjectLineKind? kind = null;
            if (record.TryGetValue("kind", out var kindText) && !string.IsNullOrWhiteSpace(kindText))
            {
                if (!ProjectVocabulary.TryParseKind(kindText, out var parsedKind))
                {
                    issue = new ProjectCsvIssue { Row = rowNumber, Message = "Kind must be manufactured or purchased." };
                    return false;
                }

                kind = parsedKind;
            }

            ProjectLineStatus? status = null;
            if (record.TryGetValue("status", out var statusText) && !string.IsNullOrWhiteSpace(statusText))
            {
                if (!ProjectVocabulary.TryParseStatus(statusText, out var parsedStatus))
                {
                    issue = new ProjectCsvIssue { Row = rowNumber, Message = "Status must be quoted, pendingSupplier, awaitingCustomer, suppliedByCustomer, or removed." };
                    return false;
                }

                status = parsedStatus;
            }

            decimal? unitCost = null;
            var unitCostProvided = false;
            if (record.TryGetValue("unitCost", out var costText) && !string.IsNullOrWhiteSpace(costText))
            {
                var cleaned = costText.Trim().Replace("$", "", StringComparison.Ordinal).Replace("₹", "", StringComparison.Ordinal).Replace(",", "", StringComparison.Ordinal);
                if (!decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var cost) || !ProjectPricing.IsValidUnitCost(cost))
                {
                    issue = new ProjectCsvIssue { Row = rowNumber, Message = "Unit cost must be a number zero or greater." };
                    return false;
                }

                unitCost = cost;
                unitCostProvided = true;
            }

            ProjectCostCurrency? currency = null;
            if (record.TryGetValue("costCurrency", out var currencyText) && !string.IsNullOrWhiteSpace(currencyText))
            {
                if (!ProjectVocabulary.TryParseCurrency(currencyText, out var parsedCurrency))
                {
                    issue = new ProjectCsvIssue { Row = rowNumber, Message = "Cost currency must be USD or INR." };
                    return false;
                }

                currency = parsedCurrency;
            }

            string? fileLink = null;
            if (record.TryGetValue("fileLink", out var linkText) && !string.IsNullOrWhiteSpace(linkText))
            {
                if (!ProjectFileLinks.TryNormalize(linkText, out var url, out var linkError))
                {
                    issue = new ProjectCsvIssue { Row = rowNumber, Message = linkError ?? "File link must be an http or https URL." };
                    return false;
                }

                fileLink = url;
            }

            var description = Optional(record, "description", 4000, rowNumber, "Description", out issue);
            if (issue != null) return false;
            var optionLabel = Optional(record, "optionLabel", 200, rowNumber, "Option label", out issue);
            if (issue != null) return false;
            var customerNeed = Optional(record, "customerNeed", 4000, rowNumber, "What we need", out issue);
            if (issue != null) return false;
            var supplier = Optional(record, "supplier", 200, rowNumber, "Supplier", out issue);
            if (issue != null) return false;
            var leadTime = Optional(record, "leadTime", 500, rowNumber, "Lead time", out issue);
            if (issue != null) return false;
            var shipping = Optional(record, "shipping", 500, rowNumber, "Shipping", out issue);
            if (issue != null) return false;

            row = new ProjectCsvRow
            {
                RowNumber = rowNumber,
                PartNumber = partNumber,
                Description = description,
                Kind = kind,
                Quantity = quantity,
                OptionLabel = optionLabel,
                Status = status,
                CustomerNeed = customerNeed,
                Supplier = supplier,
                UnitCost = unitCost,
                UnitCostProvided = unitCostProvided,
                CostCurrency = currency,
                LeadTime = leadTime,
                Shipping = shipping,
                FileLink = fileLink
            };
            return true;
        }

        private static string? Optional(Dictionary<string, string> record, string key, int max, int row, string label, out ProjectCsvIssue? issue)
        {
            issue = null;
            if (!record.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            var text = raw.Trim();
            if (text.Length > max)
            {
                issue = new ProjectCsvIssue { Row = row, Message = label + " must be " + max + " characters or fewer." };
                return null;
            }

            return text;
        }

        private static string? Cell(Dictionary<string, string> record, string key)
        {
            return record.TryGetValue(key, out var value) ? value.Trim() : null;
        }

        private static string? MapHeader(string header)
        {
            if (header.Length > MaxCellLength)
            {
                return null;
            }

            return ProjectVocabulary.Compact(header) switch
            {
                "partnumber" or "pn" or "sku" or "partno" or "part" => "partNumber",
                "description" or "partname" or "name" => "description",
                "kind" or "type" or "parttype" => "kind",
                "qty" or "quantity" or "pilotqty" => "qty",
                "optionlabel" or "option" => "optionLabel",
                "status" => "status",
                "customerneed" or "whatweneed" or "whatweneedfromthecustomer" => "customerNeed",
                "supplier" or "suppliername" => "supplier",
                "unitcost" or "cost" => "unitCost",
                "costcurrency" or "currency" => "costCurrency",
                "leadtime" => "leadTime",
                "shipping" => "shipping",
                "filelink" or "url" or "link" => "fileLink",
                _ => null
            };
        }

        private static char DetectDelimiter(string text)
        {
            var lineEnd = text.IndexOf('\n');
            var first = lineEnd >= 0 ? text[..lineEnd] : text;
            return first.Contains('\t') ? '\t' : ',';
        }

        private static List<List<string>> ParseGrid(string text, char delimiter)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new System.Text.StringBuilder();
            var inQuotes = false;
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            cell.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        AppendLimited(cell, ch);
                    }

                    continue;
                }

                if (ch == '"')
                {
                    inQuotes = true;
                }
                else if (ch == delimiter)
                {
                    row.Add(cell.ToString().Trim());
                    cell.Clear();
                }
                else if (ch == '\n' || ch == '\r')
                {
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    row.Add(cell.ToString().Trim());
                    cell.Clear();
                    if (row.Any(value => value.Length > 0))
                    {
                        rows.Add(row);
                    }

                    row = new List<string>();
                }
                else
                {
                    AppendLimited(cell, ch);
                }
            }

            row.Add(cell.ToString().Trim());
            if (row.Any(value => value.Length > 0))
            {
                rows.Add(row);
            }

            return rows;
        }

        private static void AppendLimited(System.Text.StringBuilder cell, char ch)
        {
            if (cell.Length < MaxCellLength)
            {
                cell.Append(ch);
            }
        }
    }
}
