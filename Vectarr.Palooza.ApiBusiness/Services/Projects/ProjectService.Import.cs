using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.Projects
{
    public sealed partial class ProjectService
    {
        public async Task<ProjectCommandResult<ProjectImportResult>> ImportAsync(int projectId, string? csv, string? actor, CancellationToken cancellationToken = default)
        {
            if (csv != null && csv.Length > MaxImportCharacters)
            {
                return ProjectCommandResult<ProjectImportResult>.Bad("The CSV is too large.");
            }

            var parsed = ProjectCsv.Parse(csv);
            var result = new ProjectImportResult { Issues = parsed.Issues };
            if (parsed.Rows.Count == 0)
            {
                var message = parsed.Issues.FirstOrDefault()?.Message ?? "The CSV has no part rows.";
                return ProjectCommandResult<ProjectImportResult>.Bad(message, result);
            }

            var project = await LoadAsync(projectId, tracking: true, cancellationToken);
            if (project == null)
            {
                return ProjectCommandResult<ProjectImportResult>.Missing();
            }

            var now = DateTime.UtcNow;
            var who = NormalizeActor(actor);
            var changed = false;
            var applied = 0;

            foreach (var row in parsed.Rows)
            {
                if (project.Lines.Count >= MaxLines && FindLine(project, row.PartNumber) == null)
                {
                    result.Issues.Add(new ProjectCsvIssue { Row = row.RowNumber, Message = "The project has reached the line limit." });
                    continue;
                }

                var line = FindLine(project, row.PartNumber);
                var creating = line == null;
                if (creating)
                {
                    line = new ProjectLine
                    {
                        Project = project,
                        PartNumber = row.PartNumber,
                        Description = "",
                        Kind = ProjectLineKind.Manufactured,
                        PilotQuantity = 1,
                        Status = ProjectLineStatus.PendingSupplier,
                        SortOrder = project.Lines.Count == 0 ? 1 : project.Lines.Max(item => item.SortOrder) + 1,
                        CreatedDate = now,
                        LastModified = now
                    };
                    project.Lines.Add(line);
                }

                if (!TryApplyCsvRow(project, line!, row, creating, who, now, result, out var rowChanged))
                {
                    if (creating)
                    {
                        project.Lines.Remove(line!);
                        _db.Entry(line!).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
                    }

                    continue;
                }

                applied++;
                if (creating)
                {
                    result.CreatedLines++;
                    changed = true;
                }
                else if (rowChanged)
                {
                    result.UpdatedLines++;
                    changed = true;
                }
            }

            if (applied == 0)
            {
                var message = result.Issues.FirstOrDefault()?.Message ?? "No rows were imported.";
                return ProjectCommandResult<ProjectImportResult>.Bad(message, result);
            }

            if (!changed)
            {
                return ProjectCommandResult<ProjectImportResult>.Ok(result);
            }

            project.LastModified = now;
            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectImportResult>.Ok(result);
        }

        private bool TryApplyCsvRow(
            Project project,
            ProjectLine line,
            ProjectCsvRow row,
            bool creating,
            string actor,
            DateTime now,
            ProjectImportResult result,
            out bool changed)
        {
            changed = false;
            if (RejectsContact(row.LeadTime, "Lead time", row, result)
                || RejectsContact(row.Shipping, "Shipping", row, result)
                || RejectsContact(row.OptionLabel, "Option label", row, result))
            {
                return false;
            }

            if (!TryResolveCsvOption(line, row, out var option, out var createOption, out var optionError))
            {
                result.Issues.Add(new ProjectCsvIssue { Row = row.RowNumber, Message = optionError });
                return false;
            }

            if (createOption && line.Options.Count >= MaxOptionsPerLine)
            {
                result.Issues.Add(new ProjectCsvIssue { Row = row.RowNumber, Message = "This line already has the maximum number of options." });
                return false;
            }

            var prices = line.Options.ToDictionary(item => item.Id, item => ProjectQuotes.For(project, line, item));
            var filesBefore = FileSignature(line);

            if (creating)
            {
                Record(project, actor, now, ProjectChangeFields.Created, null, line.PartNumber, true, line, null);
                changed = true;
            }

            if (row.Description != null && Clean(line.Description) != row.Description)
            {
                Record(project, actor, now, ProjectChangeFields.Description, line.Description, row.Description, true, line, null);
                line.Description = row.Description;
                changed = true;
            }

            if (row.Kind.HasValue && line.Kind != row.Kind.Value)
            {
                Record(project, actor, now, ProjectChangeFields.Kind, ProjectVocabulary.ToApi(line.Kind), ProjectVocabulary.ToApi(row.Kind.Value), true, line, null);
                line.Kind = row.Kind.Value;
                changed = true;
            }

            if (row.Quantity.HasValue && line.PilotQuantity != row.Quantity.Value)
            {
                Record(project, actor, now, ProjectChangeFields.PilotQuantity, line.PilotQuantity.ToString(System.Globalization.CultureInfo.InvariantCulture), row.Quantity.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), true, line, null);
                line.PilotQuantity = row.Quantity.Value;
                changed = true;
            }

            if (row.Status.HasValue && line.Status != row.Status.Value)
            {
                Record(project, actor, now, ProjectChangeFields.Status, ProjectVocabulary.ToApi(line.Status), ProjectVocabulary.ToApi(row.Status.Value), true, line, null);
                line.Status = row.Status.Value;
                changed = true;
            }

            if (row.CustomerNeed != null && Clean(line.CustomerNeed) != row.CustomerNeed)
            {
                Record(project, actor, now, ProjectChangeFields.CustomerNeed, line.CustomerNeed, row.CustomerNeed, true, line, null);
                line.CustomerNeed = row.CustomerNeed;
                changed = true;
            }

            if (row.LeadTime != null && Clean(line.LeadTime) != row.LeadTime)
            {
                Record(project, actor, now, ProjectChangeFields.LeadTime, line.LeadTime, row.LeadTime, true, line, null);
                line.LeadTime = row.LeadTime;
                changed = true;
            }

            if (row.Shipping != null && Clean(line.Shipping) != row.Shipping)
            {
                Record(project, actor, now, ProjectChangeFields.Shipping, line.Shipping, row.Shipping, true, line, null);
                line.Shipping = row.Shipping;
                changed = true;
            }

            if (row.FileLink != null && line.FileLinks.All(file => !string.Equals(file.Url, row.FileLink, StringComparison.OrdinalIgnoreCase)))
            {
                if (line.FileLinks.Count >= ProjectFileLinks.MaxLinksPerLine)
                {
                    result.Issues.Add(new ProjectCsvIssue { Row = row.RowNumber, Message = "This line already has the maximum number of file links." });
                }
                else
                {
                    line.FileLinks.Add(new ProjectLineFile
                    {
                        Line = line,
                        Url = row.FileLink,
                        SortOrder = line.FileLinks.Count == 0 ? 1 : line.FileLinks.Max(file => file.SortOrder) + 1,
                        CreatedDate = now,
                        LastModified = now
                    });
                    result.AddedFileLinks++;
                    changed = true;
                }
            }

            var filesAfter = FileSignature(line);
            Record(project, actor, now, ProjectChangeFields.FileLinks, filesBefore, filesAfter, true, line, null);

            if (createOption || option != null)
            {
                var before = option == null ? ProjectMoney.None : prices.GetValueOrDefault(option.Id);
                var optionCreated = false;
                if (option == null)
                {
                    option = new ProjectLineOption
                    {
                        Line = line,
                        Label = row.OptionLabel ?? "Standard",
                        CostCurrency = ProjectCostCurrency.Usd,
                        SortOrder = line.Options.Count == 0 ? 1 : line.Options.Max(item => item.SortOrder) + 1,
                        CreatedDate = now,
                        LastModified = now
                    };
                    line.Options.Add(option);
                    optionCreated = true;
                }

                var optionChanged = optionCreated;
                if (row.Supplier != null && Clean(option.SupplierName) != row.Supplier)
                {
                    Record(project, actor, now, ProjectChangeFields.SupplierName, option.SupplierName, row.Supplier, false, line, option);
                    option.SupplierName = row.Supplier;
                    optionChanged = true;
                }

                if (row.UnitCostProvided && option.UnitCost != row.UnitCost)
                {
                    Record(project, actor, now, ProjectChangeFields.UnitCost, CostText(option.UnitCost), CostText(row.UnitCost), false, line, option);
                    option.UnitCost = row.UnitCost;
                    optionChanged = true;
                }

                if (row.CostCurrency.HasValue && option.CostCurrency != row.CostCurrency.Value)
                {
                    Record(project, actor, now, ProjectChangeFields.CostCurrency, ProjectVocabulary.ToApi(option.CostCurrency), ProjectVocabulary.ToApi(row.CostCurrency.Value), false, line, option);
                    option.CostCurrency = row.CostCurrency.Value;
                    optionChanged = true;
                }

                if (optionCreated)
                {
                    Record(project, actor, now, ProjectChangeFields.OptionAdded, null, option.Label, true, line, option);
                    result.CreatedOptions++;
                }
                else if (optionChanged)
                {
                    result.UpdatedOptions++;
                }

                if (optionChanged)
                {
                    option.LastModified = now;
                    RecordPrices(project, line, option, actor, now, before, ProjectQuotes.For(project, line, option));
                    changed = true;
                }
            }

            foreach (var existing in line.Options)
            {
                if (option != null && existing == option)
                {
                    continue;
                }

                if (!prices.TryGetValue(existing.Id, out var beforeMoney))
                {
                    continue;
                }

                RecordPrices(project, line, existing, actor, now, beforeMoney, ProjectQuotes.For(project, line, existing));
            }

            if (changed)
            {
                line.LastModified = now;
            }

            return true;
        }

        private static bool TryResolveCsvOption(ProjectLine line, ProjectCsvRow row, out ProjectLineOption? option, out bool createOption, out string error)
        {
            option = null;
            createOption = false;
            error = "";
            var wantsOption = row.OptionLabel != null || row.Supplier != null || row.UnitCostProvided || row.CostCurrency != null;
            if (!wantsOption)
            {
                return true;
            }

            if (row.OptionLabel != null)
            {
                option = line.Options.FirstOrDefault(item => string.Equals(item.Label, row.OptionLabel, StringComparison.OrdinalIgnoreCase));
                createOption = option == null;
                return true;
            }

            if (line.Options.Count > 1)
            {
                error = "optionLabel is required when a line has more than one option.";
                return false;
            }

            if (line.Options.Count == 1)
            {
                option = line.Options.First();
                return true;
            }

            createOption = true;
            return true;
        }

        private static bool RejectsContact(string? value, string label, ProjectCsvRow row, ProjectImportResult result)
        {
            if (!ProjectCustomerText.ContainsContact(value))
            {
                return false;
            }

            result.Issues.Add(new ProjectCsvIssue { Row = row.RowNumber, Message = ProjectCustomerText.RejectionMessage(label) });
            return true;
        }

        private static ProjectLine? FindLine(Project project, string partNumber) =>
            project.Lines.FirstOrDefault(line => string.Equals(line.PartNumber, partNumber, StringComparison.OrdinalIgnoreCase));
    }
}
