using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.Projects
{
    public sealed partial class ProjectService
    {
        public async Task<ProjectCommandResult<ProjectLineModel>> AddLineAsync(int projectId, ProjectLineWriteRequest? request, string? actor, CancellationToken cancellationToken = default)
        {
            var project = await LoadAsync(projectId, tracking: true, cancellationToken);
            if (project == null)
            {
                return ProjectCommandResult<ProjectLineModel>.Missing();
            }

            if (project.Lines.Count >= MaxLines)
            {
                return ProjectCommandResult<ProjectLineModel>.Bad("A project can contain at most " + MaxLines + " lines.");
            }

            if (!TryNormalizeLine(request, creating: true, project, out var normalized, out var error))
            {
                return ProjectCommandResult<ProjectLineModel>.Bad(error);
            }

            var now = DateTime.UtcNow;
            var who = NormalizeActor(actor);
            var line = new ProjectLine
            {
                Project = project,
                CreatedDate = now,
                LastModified = now
            };
            ApplyLine(line, normalized);
            if (!TryApplyFiles(line, normalized.Files, now, out error))
            {
                return ProjectCommandResult<ProjectLineModel>.Bad(error);
            }

            var options = new List<ProjectLineOption>();
            if (normalized.Options != null)
            {
                if (normalized.Options.Count > MaxOptionsPerLine)
                {
                    return ProjectCommandResult<ProjectLineModel>.Bad("A line can contain at most " + MaxOptionsPerLine + " options.");
                }

                var sort = 1;
                foreach (var optionInput in normalized.Options)
                {
                    if (options.Any(option => string.Equals(option.Label, optionInput.Label, StringComparison.OrdinalIgnoreCase)))
                    {
                        return ProjectCommandResult<ProjectLineModel>.Bad("Each option on a line needs its own label.");
                    }

                    var option = new ProjectLineOption
                    {
                        Line = line,
                        SortOrder = sort++,
                        CreatedDate = now,
                        LastModified = now
                    };
                    ApplyOption(option, optionInput, now);
                    options.Add(option);
                    line.Options.Add(option);
                }
            }

            project.Lines.Add(line);
            project.LastModified = now;
            Record(project, who, now, ProjectChangeFields.Created, null, line.PartNumber, customerVisible: true, line, option: null);
            foreach (var option in options)
            {
                RecordOptionAdded(project, line, option, who, now);
            }

            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectLineModel>.Ok(ProjectMapper.ToLine(project, line));
        }

        public async Task<ProjectCommandResult<ProjectLineModel>> UpdateLineAsync(int projectId, int lineId, ProjectLineWriteRequest? request, string? actor, CancellationToken cancellationToken = default)
        {
            var project = await LoadAsync(projectId, tracking: true, cancellationToken);
            var line = project?.Lines.FirstOrDefault(item => item.Id == lineId);
            if (project == null || line == null)
            {
                return ProjectCommandResult<ProjectLineModel>.Missing();
            }

            if (!TryNormalizeLine(request, creating: false, project, out var normalized, out var error))
            {
                return ProjectCommandResult<ProjectLineModel>.Bad(error);
            }

            var now = DateTime.UtcNow;
            var who = NormalizeActor(actor);
            var prices = line.Options.ToDictionary(option => option.Id, option => ProjectQuotes.For(project, line, option));
            var filesBefore = FileSignature(line);
            var dirty = false;

            dirty |= Record(project, who, now, ProjectChangeFields.PartNumber, line.PartNumber, normalized.PartNumber, true, line, null);
            dirty |= Record(project, who, now, ProjectChangeFields.Description, line.Description, normalized.Description, true, line, null);
            dirty |= Record(project, who, now, ProjectChangeFields.Kind, ProjectVocabulary.ToApi(line.Kind), ProjectVocabulary.ToApi(normalized.Kind), true, line, null);
            dirty |= Record(project, who, now, ProjectChangeFields.PilotQuantity, line.PilotQuantity.ToString(System.Globalization.CultureInfo.InvariantCulture), normalized.PilotQuantity.ToString(System.Globalization.CultureInfo.InvariantCulture), true, line, null);
            dirty |= Record(project, who, now, ProjectChangeFields.Status, ProjectVocabulary.ToApi(line.Status), ProjectVocabulary.ToApi(normalized.Status), true, line, null);
            dirty |= Record(project, who, now, ProjectChangeFields.CustomerNeed, line.CustomerNeed, normalized.CustomerNeed, true, line, null);
            dirty |= Record(project, who, now, ProjectChangeFields.LeadTime, line.LeadTime, normalized.LeadTime, true, line, null);
            dirty |= Record(project, who, now, ProjectChangeFields.Shipping, line.Shipping, normalized.Shipping, true, line, null);

            ApplyLine(line, normalized);
            if (normalized.Files != null)
            {
                TryApplyFiles(line, normalized.Files, now, out _);
            }

            var filesAfter = FileSignature(line);
            dirty |= Record(project, who, now, ProjectChangeFields.FileLinks, filesBefore, filesAfter, true, line, null);
            foreach (var option in line.Options)
            {
                var after = ProjectQuotes.For(project, line, option);
                if (!SameMoney(prices[option.Id], after))
                {
                    RecordPrices(project, line, option, who, now, prices[option.Id], after);
                    dirty = true;
                }
            }

            if (dirty)
            {
                line.LastModified = now;
                project.LastModified = now;
                await _db.SaveChangesAsync(cancellationToken);
            }

            return ProjectCommandResult<ProjectLineModel>.Ok(ProjectMapper.ToLine(project, line));
        }

        public async Task<ProjectCommandResult<ProjectMessage>> DeleteLineAsync(int projectId, int lineId, string? actor, CancellationToken cancellationToken = default)
        {
            var project = await LoadAsync(projectId, tracking: true, cancellationToken);
            var line = project?.Lines.FirstOrDefault(item => item.Id == lineId);
            if (project == null || line == null)
            {
                return ProjectCommandResult<ProjectMessage>.Missing();
            }

            var now = DateTime.UtcNow;
            Record(project, NormalizeActor(actor), now, ProjectChangeFields.Removed, line.PartNumber, null, customerVisible: true, line: null, option: null, partNumber: line.PartNumber);
            _db.ProjectLines.Remove(line);
            project.LastModified = now;
            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectMessage>.Ok(new ProjectMessage("Deleted."));
        }

        public async Task<ProjectCommandResult<ProjectOptionModel>> AddOptionAsync(int projectId, int lineId, ProjectOptionWriteRequest? request, string? actor, CancellationToken cancellationToken = default)
        {
            var project = await LoadAsync(projectId, tracking: true, cancellationToken);
            var line = project?.Lines.FirstOrDefault(item => item.Id == lineId);
            if (project == null || line == null)
            {
                return ProjectCommandResult<ProjectOptionModel>.Missing();
            }

            if (line.Options.Count >= MaxOptionsPerLine)
            {
                return ProjectCommandResult<ProjectOptionModel>.Bad("A line can contain at most " + MaxOptionsPerLine + " options.");
            }

            if (!TryNormalizeOption(request, out var normalized, out var error))
            {
                return ProjectCommandResult<ProjectOptionModel>.Bad(error);
            }

            if (line.Options.Any(option => string.Equals(option.Label, normalized.Label, StringComparison.OrdinalIgnoreCase)))
            {
                return ProjectCommandResult<ProjectOptionModel>.Bad("This line already has an option with that label.");
            }

            var now = DateTime.UtcNow;
            var who = NormalizeActor(actor);
            var optionEntity = new ProjectLineOption
            {
                Line = line,
                SortOrder = line.Options.Count == 0 ? 1 : line.Options.Max(option => option.SortOrder) + 1,
                CreatedDate = now,
                LastModified = now
            };
            ApplyOption(optionEntity, normalized, now);
            line.Options.Add(optionEntity);
            line.LastModified = now;
            project.LastModified = now;
            RecordOptionAdded(project, line, optionEntity, who, now);
            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectOptionModel>.Ok(ProjectMapper.ToOption(project, line, optionEntity));
        }

        public async Task<ProjectCommandResult<ProjectOptionModel>> UpdateOptionAsync(int projectId, int lineId, int optionId, ProjectOptionWriteRequest? request, string? actor, CancellationToken cancellationToken = default)
        {
            var project = await LoadAsync(projectId, tracking: true, cancellationToken);
            var line = project?.Lines.FirstOrDefault(item => item.Id == lineId);
            var option = line?.Options.FirstOrDefault(item => item.Id == optionId);
            if (project == null || line == null || option == null)
            {
                return ProjectCommandResult<ProjectOptionModel>.Missing();
            }

            if (!TryNormalizeOption(request, out var normalized, out var error))
            {
                return ProjectCommandResult<ProjectOptionModel>.Bad(error);
            }

            if (line.Options.Any(item => item.Id != option.Id && string.Equals(item.Label, normalized.Label, StringComparison.OrdinalIgnoreCase)))
            {
                return ProjectCommandResult<ProjectOptionModel>.Bad("This line already has an option with that label.");
            }

            var now = DateTime.UtcNow;
            var who = NormalizeActor(actor);
            var beforeMoney = ProjectQuotes.For(project, line, option);
            Record(project, who, now, ProjectChangeFields.OptionLabel, option.Label, normalized.Label, true, line, option);
            Record(project, who, now, ProjectChangeFields.SupplierName, option.SupplierName, normalized.SupplierName, false, line, option);
            Record(project, who, now, ProjectChangeFields.UnitCost, CostText(option.UnitCost), CostText(normalized.UnitCost), false, line, option);
            Record(project, who, now, ProjectChangeFields.CostCurrency, ProjectVocabulary.ToApi(option.CostCurrency), ProjectVocabulary.ToApi(normalized.CostCurrency), false, line, option);
            Record(project, who, now, ProjectChangeFields.MarkupPercent, MarkupText(option.MarkupPercentOverride), MarkupText(normalized.MarkupPercentOverride), false, line, option);
            Record(project, who, now, ProjectChangeFields.CustomerNote, option.CustomerNote, normalized.CustomerNote, true, line, option);

            ApplyOption(option, normalized, now);
            RecordPrices(project, line, option, who, now, beforeMoney, ProjectQuotes.For(project, line, option));
            option.LastModified = now;
            line.LastModified = now;
            project.LastModified = now;
            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectOptionModel>.Ok(ProjectMapper.ToOption(project, line, option));
        }

        public async Task<ProjectCommandResult<ProjectMessage>> DeleteOptionAsync(int projectId, int lineId, int optionId, string? actor, CancellationToken cancellationToken = default)
        {
            var project = await LoadAsync(projectId, tracking: true, cancellationToken);
            var line = project?.Lines.FirstOrDefault(item => item.Id == lineId);
            var option = line?.Options.FirstOrDefault(item => item.Id == optionId);
            if (project == null || line == null || option == null)
            {
                return ProjectCommandResult<ProjectMessage>.Missing();
            }

            var now = DateTime.UtcNow;
            var who = NormalizeActor(actor);
            var beforeMoney = ProjectQuotes.For(project, line, option);
            Record(project, who, now, ProjectChangeFields.OptionRemoved, option.Label, null, true, line, option: null, optionLabel: option.Label);
            RecordPrices(project, line, option, who, now, beforeMoney, ProjectMoney.None);
            // The price rows above point at the option. Detach that link before the delete so the history row survives.
            foreach (var change in _db.ChangeTracker.Entries<ProjectChange>().Select(entry => entry.Entity))
            {
                if (change.Option == option)
                {
                    change.Option = null;
                    change.OptionLabel = option.Label;
                }
            }

            _db.ProjectLineOptions.Remove(option);
            line.LastModified = now;
            project.LastModified = now;
            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectMessage>.Ok(new ProjectMessage("Deleted."));
        }

        public async Task<ProjectCommandResult<ProjectBulkUpdateResult>> BulkUpdateAsync(int projectId, ProjectLineBulkUpdate? update, string? actor, CancellationToken cancellationToken = default)
        {
            if (update == null || update.LineIds.Count == 0 || !update.HasField)
            {
                return ProjectCommandResult<ProjectBulkUpdateResult>.Bad("Choose at least one line and one field.");
            }

            if (update.LineIds.Count > MaxLines)
            {
                return ProjectCommandResult<ProjectBulkUpdateResult>.Bad("Too many lines in one update.");
            }

            ProjectLineStatus status = default;
            if (update.SetStatus && !ProjectVocabulary.TryParseStatus(update.Status, out status))
            {
                return ProjectCommandResult<ProjectBulkUpdateResult>.Bad("Status must be quoted, pendingSupplier, awaitingCustomer, suppliedByCustomer, or removed.");
            }

            ProjectLineKind kind = default;
            if (update.SetKind && !ProjectVocabulary.TryParseKind(update.Kind, out kind))
            {
                return ProjectCommandResult<ProjectBulkUpdateResult>.Bad("Kind must be manufactured or purchased.");
            }

            string? customerNeed = null;
            if (update.SetCustomerNeed && !TryText(update.CustomerNeed, 4000, "What we need", required: false, out customerNeed, out var needError))
            {
                return ProjectCommandResult<ProjectBulkUpdateResult>.Bad(needError);
            }

            string? leadTime = null;
            if (update.SetLeadTime && !TryCustomerField(update.LeadTime, 500, "Lead time", required: false, out leadTime, out var leadError))
            {
                return ProjectCommandResult<ProjectBulkUpdateResult>.Bad(leadError);
            }

            string? shipping = null;
            if (update.SetShipping && !TryCustomerField(update.Shipping, 500, "Shipping", required: false, out shipping, out var shippingError))
            {
                return ProjectCommandResult<ProjectBulkUpdateResult>.Bad(shippingError);
            }

            var project = await LoadAsync(projectId, tracking: true, cancellationToken);
            if (project == null)
            {
                return ProjectCommandResult<ProjectBulkUpdateResult>.Missing();
            }

            var ids = update.LineIds.Distinct().ToList();
            var lines = new List<ProjectLine>();
            foreach (var id in ids)
            {
                var line = project.Lines.FirstOrDefault(item => item.Id == id);
                if (line == null)
                {
                    return ProjectCommandResult<ProjectBulkUpdateResult>.Bad("A line id does not belong to this project.");
                }

                lines.Add(line);
            }

            var now = DateTime.UtcNow;
            var who = NormalizeActor(actor);
            var updated = 0;
            foreach (var line in lines)
            {
                var prices = line.Options.ToDictionary(option => option.Id, option => ProjectQuotes.For(project, line, option));
                var changed = false;
                if (update.SetStatus && line.Status != status)
                {
                    Record(project, who, now, ProjectChangeFields.Status, ProjectVocabulary.ToApi(line.Status), ProjectVocabulary.ToApi(status), true, line, null);
                    line.Status = status;
                    changed = true;
                }

                if (update.SetKind && line.Kind != kind)
                {
                    Record(project, who, now, ProjectChangeFields.Kind, ProjectVocabulary.ToApi(line.Kind), ProjectVocabulary.ToApi(kind), true, line, null);
                    line.Kind = kind;
                    changed = true;
                }

                if (update.SetCustomerNeed && Clean(line.CustomerNeed) != customerNeed)
                {
                    Record(project, who, now, ProjectChangeFields.CustomerNeed, line.CustomerNeed, customerNeed, true, line, null);
                    line.CustomerNeed = customerNeed;
                    changed = true;
                }

                if (update.SetLeadTime && Clean(line.LeadTime) != leadTime)
                {
                    Record(project, who, now, ProjectChangeFields.LeadTime, line.LeadTime, leadTime, true, line, null);
                    line.LeadTime = leadTime;
                    changed = true;
                }

                if (update.SetShipping && Clean(line.Shipping) != shipping)
                {
                    Record(project, who, now, ProjectChangeFields.Shipping, line.Shipping, shipping, true, line, null);
                    line.Shipping = shipping;
                    changed = true;
                }

                if (!changed)
                {
                    continue;
                }

                foreach (var option in line.Options)
                {
                    RecordPrices(project, line, option, who, now, prices[option.Id], ProjectQuotes.For(project, line, option));
                }

                line.LastModified = now;
                updated++;
            }

            if (updated > 0)
            {
                project.LastModified = now;
                await _db.SaveChangesAsync(cancellationToken);
            }

            return ProjectCommandResult<ProjectBulkUpdateResult>.Ok(new ProjectBulkUpdateResult { Updated = updated });
        }

        private void RecordOptionAdded(Project project, ProjectLine line, ProjectLineOption option, string actor, DateTime now)
        {
            Record(project, actor, now, ProjectChangeFields.OptionAdded, null, option.Label, true, line, option);
            if (Clean(option.CustomerNote) != null)
            {
                Record(project, actor, now, ProjectChangeFields.CustomerNote, null, option.CustomerNote, true, line, option);
            }

            Record(project, actor, now, ProjectChangeFields.SupplierName, null, option.SupplierName, false, line, option);
            Record(project, actor, now, ProjectChangeFields.UnitCost, null, CostText(option.UnitCost), false, line, option);
            Record(project, actor, now, ProjectChangeFields.CostCurrency, null, ProjectVocabulary.ToApi(option.CostCurrency), false, line, option);
            Record(project, actor, now, ProjectChangeFields.MarkupPercent, null, MarkupText(option.MarkupPercentOverride), false, line, option);
            RecordPrices(project, line, option, actor, now, ProjectMoney.None, ProjectQuotes.For(project, line, option));
        }

        private static void ApplyLine(ProjectLine line, NormalizedLine normalized)
        {
            line.PartNumber = normalized.PartNumber;
            line.Description = normalized.Description;
            line.Kind = normalized.Kind;
            line.PilotQuantity = normalized.PilotQuantity;
            line.Status = normalized.Status;
            line.CustomerNeed = normalized.CustomerNeed;
            line.LeadTime = normalized.LeadTime;
            line.Shipping = normalized.Shipping;
            if (normalized.SortOrder.HasValue)
            {
                line.SortOrder = normalized.SortOrder.Value;
            }
        }

        private static void ApplyOption(ProjectLineOption option, NormalizedOption normalized, DateTime now)
        {
            option.Label = normalized.Label;
            option.SupplierName = normalized.SupplierName;
            option.UnitCost = normalized.UnitCost;
            option.CostCurrency = normalized.CostCurrency;
            option.MarkupPercentOverride = normalized.MarkupPercentOverride;
            option.CustomerNote = normalized.CustomerNote;
            option.LastModified = now;
        }

        private bool TryApplyFiles(ProjectLine line, IReadOnlyList<(string Url, string? Label)>? files, DateTime now, out string error)
        {
            error = "";
            if (files == null)
            {
                return true;
            }

            if (files.Count > ProjectFileLinks.MaxLinksPerLine)
            {
                error = "A line can contain at most " + ProjectFileLinks.MaxLinksPerLine + " file links.";
                return false;
            }

            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sort = 1;
            foreach (var file in files)
            {
                keep.Add(file.Url);
                var existing = line.FileLinks.FirstOrDefault(item => string.Equals(item.Url, file.Url, StringComparison.OrdinalIgnoreCase));
                if (existing == null)
                {
                    line.FileLinks.Add(new ProjectLineFile
                    {
                        Line = line,
                        Url = file.Url,
                        Label = file.Label,
                        SortOrder = sort,
                        CreatedDate = now,
                        LastModified = now
                    });
                }
                else
                {
                    existing.Url = file.Url;
                    existing.Label = file.Label;
                    existing.SortOrder = sort;
                    existing.LastModified = now;
                }

                sort++;
            }

            foreach (var existing in line.FileLinks.Where(item => !keep.Contains(item.Url)).ToList())
            {
                line.FileLinks.Remove(existing);
                _db.ProjectLineFiles.Remove(existing);
            }

            return true;
        }

        private static bool TryNormalizeLine(
            ProjectLineWriteRequest? request,
            bool creating,
            Project project,
            out NormalizedLine normalized,
            out string error)
        {
            normalized = new NormalizedLine();
            if (request == null)
            {
                error = "A line body is required.";
                return false;
            }

            if (!TryText(request.PartNumber, 128, "Part number", required: true, out var partNumber, out error))
            {
                return false;
            }

            if (!TryText(request.Description, 4000, "Description", required: false, out var description, out error))
            {
                return false;
            }

            ProjectLineKind kind;
            if (string.IsNullOrWhiteSpace(request.Kind))
            {
                if (!creating)
                {
                    error = "Kind is required.";
                    return false;
                }

                kind = ProjectLineKind.Manufactured;
            }
            else if (!ProjectVocabulary.TryParseKind(request.Kind, out kind))
            {
                error = "Kind must be manufactured or purchased.";
                return false;
            }

            int quantity;
            if (!request.PilotQuantity.HasValue)
            {
                if (!creating)
                {
                    error = "Pilot quantity is required.";
                    return false;
                }

                quantity = 1;
            }
            else if (request.PilotQuantity.Value < 1 || request.PilotQuantity.Value > ProjectPricing.MaxPilotQuantity)
            {
                error = "Pilot quantity must be a whole number greater than zero.";
                return false;
            }
            else
            {
                quantity = request.PilotQuantity.Value;
            }

            ProjectLineStatus status;
            if (string.IsNullOrWhiteSpace(request.Status))
            {
                if (!creating)
                {
                    error = "Status is required.";
                    return false;
                }

                status = ProjectLineStatus.PendingSupplier;
            }
            else if (!ProjectVocabulary.TryParseStatus(request.Status, out status))
            {
                error = "Status must be quoted, pendingSupplier, awaitingCustomer, suppliedByCustomer, or removed.";
                return false;
            }

            if (!TryText(request.CustomerNeed, 4000, "What we need", required: false, out var customerNeed, out error)
                || !TryCustomerField(request.LeadTime, 500, "Lead time", required: false, out var leadTime, out error)
                || !TryCustomerField(request.Shipping, 500, "Shipping", required: false, out var shipping, out error))
            {
                return false;
            }

            List<(string Url, string? Label)>? files = null;
            if (request.FileLinks != null)
            {
                if (request.FileLinks.Count > ProjectFileLinks.MaxLinksPerLine)
                {
                    error = "A line can contain at most " + ProjectFileLinks.MaxLinksPerLine + " file links.";
                    return false;
                }

                files = new List<(string Url, string? Label)>();
                foreach (var link in request.FileLinks)
                {
                    if (!ProjectFileLinks.TryNormalize(link?.Url, out var url, out var linkError))
                    {
                        error = linkError ?? "File links must be http or https URLs.";
                        return false;
                    }

                    if (!TryText(link?.Label, ProjectFileLinks.MaxLabelLength, "File link label", required: false, out var label, out error))
                    {
                        return false;
                    }

                    if (files.Any(file => string.Equals(file.Url, url, StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    files.Add((url, label));
                }
            }

            List<NormalizedOption>? options = null;
            if (creating && request.Options != null)
            {
                options = new List<NormalizedOption>();
                foreach (var option in request.Options)
                {
                    if (!TryNormalizeOption(option, out var normalizedOption, out error))
                    {
                        return false;
                    }

                    options.Add(normalizedOption);
                }
            }

            var sort = request.SortOrder;
            if (!sort.HasValue && creating)
            {
                sort = project.Lines.Count == 0 ? 1 : project.Lines.Max(line => line.SortOrder) + 1;
            }

            if (sort.HasValue && (sort.Value < 0 || sort.Value > 1_000_000))
            {
                error = "Sort order is out of range.";
                return false;
            }

            normalized = new NormalizedLine
            {
                PartNumber = partNumber!,
                Description = description ?? "",
                Kind = kind,
                PilotQuantity = quantity,
                Status = status,
                CustomerNeed = customerNeed,
                LeadTime = leadTime,
                Shipping = shipping,
                SortOrder = sort,
                Files = files,
                Options = options
            };
            error = "";
            return true;
        }

        private static bool TryNormalizeOption(ProjectOptionWriteRequest? request, out NormalizedOption normalized, out string error)
        {
            normalized = new NormalizedOption();
            if (request == null)
            {
                error = "An option body is required.";
                return false;
            }

            if (!TryCustomerField(request.Label, 200, "Option label", required: true, out var label, out error)
                || !TryText(request.SupplierName, 200, "Supplier", required: false, out var supplier, out error)
                || !TryCustomerField(request.CustomerNote, 2000, "Customer note", required: false, out var note, out error))
            {
                return false;
            }

            if (request.UnitCost.HasValue && !ProjectPricing.IsValidUnitCost(request.UnitCost.Value))
            {
                error = "Unit cost must be a number zero or greater.";
                return false;
            }

            var currency = ProjectCostCurrency.Usd;
            if (!string.IsNullOrWhiteSpace(request.CostCurrency))
            {
                if (!ProjectVocabulary.TryParseCurrency(request.CostCurrency, out currency))
                {
                    error = "Cost currency must be USD or INR.";
                    return false;
                }
            }

            if (request.MarkupPercentOverride.HasValue && !ProjectPricing.IsValidMarkup(request.MarkupPercentOverride.Value))
            {
                error = "Markup override must be between 0 and 1000 percent.";
                return false;
            }

            normalized = new NormalizedOption
            {
                Label = label!,
                SupplierName = supplier,
                UnitCost = request.UnitCost,
                CostCurrency = currency,
                MarkupPercentOverride = request.MarkupPercentOverride,
                CustomerNote = note
            };
            error = "";
            return true;
        }

        private sealed class NormalizedLine
        {
            public string PartNumber { get; init; } = "";
            public string Description { get; init; } = "";
            public ProjectLineKind Kind { get; init; }
            public int PilotQuantity { get; init; }
            public ProjectLineStatus Status { get; init; }
            public string? CustomerNeed { get; init; }
            public string? LeadTime { get; init; }
            public string? Shipping { get; init; }
            public int? SortOrder { get; init; }
            public List<(string Url, string? Label)>? Files { get; init; }
            public List<NormalizedOption>? Options { get; init; }
        }

        private sealed class NormalizedOption
        {
            public string Label { get; init; } = "";
            public string? SupplierName { get; init; }
            public decimal? UnitCost { get; init; }
            public ProjectCostCurrency CostCurrency { get; init; }
            public decimal? MarkupPercentOverride { get; init; }
            public string? CustomerNote { get; init; }
        }
    }
}
