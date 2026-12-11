using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.Projects
{
    internal static class ProjectQuotes
    {
        public static decimal Markup(Project project, ProjectLineOption option) =>
            option.MarkupPercentOverride ?? project.DefaultMarkupPercent;

        public static ProjectMoney For(Project project, ProjectLine line, ProjectLineOption option) =>
            ProjectPricing.Quote(
                option.UnitCost,
                option.CostCurrency,
                Markup(project, option),
                project.UsdToInrRate,
                line.PilotQuantity);
    }

    internal static class ProjectMapper
    {
        public const int AdminHistoryLimit = 100;
        public const int PublicHistoryLimit = 50;

        public static DateTime Utc(DateTime value) => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        public static ProjectDetail ToDetail(Project project, IReadOnlyList<ProjectChange> changes) => new()
        {
            Id = project.Id,
            Name = project.Name,
            CustomerDisplayName = project.CustomerDisplayName,
            Notes = project.Notes,
            DefaultMarkupPercent = project.DefaultMarkupPercent,
            UsdToInrRate = project.UsdToInrRate,
            ExchangeRateSourceNote = project.ExchangeRateSourceNote,
            TaxLabel = project.TaxLabel,
            ShareLink = ShareState(project),
            CreatedAt = Utc(project.CreatedDate),
            UpdatedAt = Utc(project.LastModified),
            Lines = OrderedLines(project).Select(line => ToLine(project, line)).ToList(),
            RecentChanges = changes.Take(AdminHistoryLimit).Select(ToChange).ToList()
        };

        public static ProjectLineModel ToLine(Project project, ProjectLine line) => new()
        {
            Id = line.Id,
            PartNumber = line.PartNumber,
            Description = line.Description,
            Kind = ProjectVocabulary.ToApi(line.Kind),
            PilotQuantity = line.PilotQuantity,
            Status = ProjectVocabulary.ToApi(line.Status),
            CustomerNeed = line.CustomerNeed,
            LeadTime = line.LeadTime,
            Shipping = line.Shipping,
            SortOrder = line.SortOrder,
            UpdatedAt = Utc(line.LastModified),
            FileLinks = OrderedFiles(line).Select(ToFile).ToList(),
            Options = OrderedOptions(line).Select(option => ToOption(project, line, option)).ToList()
        };

        public static ProjectOptionModel ToOption(Project project, ProjectLine line, ProjectLineOption option)
        {
            var money = ProjectQuotes.For(project, line, option);
            return new ProjectOptionModel
            {
                Id = option.Id,
                Label = option.Label,
                SupplierName = option.SupplierName,
                UnitCost = option.UnitCost,
                CostCurrency = ProjectVocabulary.ToApi(option.CostCurrency),
                MarkupPercentOverride = option.MarkupPercentOverride,
                AppliedMarkupPercent = ProjectQuotes.Markup(project, option),
                CustomerNote = option.CustomerNote,
                UnitPriceUsd = money.UnitPriceUsd,
                UnitPriceInr = money.UnitPriceInr,
                LinePriceUsd = money.LinePriceUsd,
                LinePriceInr = money.LinePriceInr,
                SortOrder = option.SortOrder
            };
        }

        /// <summary>
        /// Builds the customer payload by copying only customer-safe fields.
        /// Supplier, cost, currency, markup, the exchange rate, and internal notes are not read onto this object.
        /// </summary>
        public static PublicProjectResponse ToPublic(Project project, IReadOnlyList<ProjectChange> changes) => new()
        {
            Name = project.Name,
            TaxLabel = project.TaxLabel,
            UpdatedAt = Utc(project.LastModified),
            Lines = OrderedLines(project).Select(line => ToPublicLine(project, line)).ToList(),
            RecentChanges = changes
                .Where(change => change.CustomerVisible && ProjectChangeFields.CustomerVisible.Contains(change.Field))
                .Take(PublicHistoryLimit)
                .Select(ToPublicChange)
                .ToList()
        };

        public static ProjectShareLinkState ShareState(Project project) => new()
        {
            Active = project.ShareTokenHash != null && project.ShareTokenRevokedAt == null,
            CreatedAt = project.ShareTokenCreatedAt.HasValue ? Utc(project.ShareTokenCreatedAt.Value) : null,
            RevokedAt = project.ShareTokenRevokedAt.HasValue ? Utc(project.ShareTokenRevokedAt.Value) : null
        };

        private static PublicProjectLineModel ToPublicLine(Project project, ProjectLine line) => new()
        {
            Id = line.Id,
            PartNumber = line.PartNumber,
            Description = line.Description,
            Kind = ProjectVocabulary.ToApi(line.Kind),
            PilotQuantity = line.PilotQuantity,
            Status = ProjectVocabulary.ToApi(line.Status),
            CustomerNeed = line.CustomerNeed,
            LeadTime = ProjectCustomerText.ForCustomer(line.LeadTime),
            Shipping = ProjectCustomerText.ForCustomer(line.Shipping),
            SortOrder = line.SortOrder,
            UpdatedAt = Utc(line.LastModified),
            FileLinks = OrderedFiles(line).Select(ToFile).ToList(),
            Options = OrderedOptions(line).Select(option => ToPublicOption(project, line, option)).ToList()
        };

        private static PublicProjectOptionModel ToPublicOption(Project project, ProjectLine line, ProjectLineOption option)
        {
            var money = ProjectQuotes.For(project, line, option);
            return new PublicProjectOptionModel
            {
                Id = option.Id,
                Label = ProjectCustomerText.ForCustomer(option.Label) ?? "Option",
                CustomerNote = ProjectCustomerText.ForCustomer(option.CustomerNote),
                UnitPriceUsd = money.UnitPriceUsd,
                UnitPriceInr = money.UnitPriceInr,
                LinePriceUsd = money.LinePriceUsd,
                LinePriceInr = money.LinePriceInr
            };
        }

        private static ProjectFileLinkModel ToFile(ProjectLineFile file) => new()
        {
            Id = file.Id,
            Url = file.Url,
            Label = file.Label
        };

        private static ProjectChangeModel ToChange(ProjectChange change) => new()
        {
            Id = change.Id,
            LineId = change.ProjectLineId,
            PartNumber = change.PartNumber,
            OptionId = change.ProjectLineOptionId,
            OptionLabel = change.OptionLabel,
            Field = change.Field,
            OldValue = change.OldValue,
            NewValue = change.NewValue,
            ChangedAt = Utc(change.CreatedDate),
            ChangedBy = change.ChangedBy
        };

        private static PublicProjectChangeModel ToPublicChange(ProjectChange change) => new()
        {
            Id = change.Id,
            LineId = change.ProjectLineId,
            PartNumber = change.PartNumber,
            OptionId = change.ProjectLineOptionId,
            OptionLabel = PublicHistoryValue(ProjectChangeFields.OptionLabel, change.OptionLabel),
            Field = change.Field,
            OldValue = PublicHistoryValue(change.Field, change.OldValue),
            NewValue = PublicHistoryValue(change.Field, change.NewValue),
            ChangedAt = Utc(change.CreatedDate)
        };

        private static string? PublicHistoryValue(string field, string? value)
        {
            if (field is ProjectChangeFields.LeadTime
                or ProjectChangeFields.Shipping
                or ProjectChangeFields.CustomerNote
                or ProjectChangeFields.OptionLabel
                or ProjectChangeFields.OptionAdded
                or ProjectChangeFields.OptionRemoved)
            {
                return ProjectCustomerText.ForCustomer(value);
            }

            return value;
        }

        private static IEnumerable<ProjectLine> OrderedLines(Project project) =>
            project.Lines.OrderBy(line => line.SortOrder).ThenBy(line => line.Id);

        private static IEnumerable<ProjectLineOption> OrderedOptions(ProjectLine line) =>
            line.Options.OrderBy(option => option.SortOrder).ThenBy(option => option.Id);

        private static IEnumerable<ProjectLineFile> OrderedFiles(ProjectLine line) =>
            line.FileLinks.OrderBy(file => file.SortOrder).ThenBy(file => file.Id);
    }
}
