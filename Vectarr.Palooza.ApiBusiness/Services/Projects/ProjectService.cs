using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.Projects
{
    public sealed class ProjectCommandResult<T>
    {
        public T? Value { get; private init; }
        public string? Error { get; private init; }
        public bool NotFound { get; private init; }
        public bool Conflict { get; private init; }

        public static ProjectCommandResult<T> Ok(T value) => new() { Value = value };
        public static ProjectCommandResult<T> Missing() => new() { NotFound = true };
        public static ProjectCommandResult<T> Bad(string error) => new() { Error = error };
        public static ProjectCommandResult<T> Bad(string error, T value) => new() { Error = error, Value = value };
        public static ProjectCommandResult<T> Clash(string error) => new() { Conflict = true, Error = error };
    }

    public sealed class PublicProjectHit
    {
        public string Version { get; init; } = "";
        public DateTime UpdatedAt { get; init; }
        public PublicProjectResponse? Body { get; init; }
    }

    public sealed partial class ProjectService
    {
        public const int MaxLines = 5000;
        public const int MaxOptionsPerLine = 20;
        public const int MaxImportCharacters = 2_000_000;

        private static readonly string[] PublicChangeFields = ProjectChangeFields.CustomerVisible.ToArray();

        private readonly VectarrPostgresDBContext _db;

        public ProjectService(VectarrPostgresDBContext db)
        {
            _db = db;
        }

        public async Task<ProjectListResponse> ListAsync(CancellationToken cancellationToken = default)
        {
            var projects = await _db.Projects.AsNoTracking()
                .OrderByDescending(project => project.LastModified)
                .ThenByDescending(project => project.Id)
                .Select(project => new ProjectSummary
                {
                    Id = project.Id,
                    Name = project.Name,
                    CustomerDisplayName = project.CustomerDisplayName,
                    DefaultMarkupPercent = project.DefaultMarkupPercent,
                    UsdToInrRate = project.UsdToInrRate,
                    TaxLabel = project.TaxLabel,
                    LineCount = project.Lines.Count,
                    HasActiveShareLink = project.ShareTokenHash != null && project.ShareTokenRevokedAt == null,
                    CreatedAt = project.CreatedDate,
                    UpdatedAt = project.LastModified
                })
                .ToListAsync(cancellationToken);

            foreach (var project in projects)
            {
                project.CreatedAt = ProjectMapper.Utc(project.CreatedAt);
                project.UpdatedAt = ProjectMapper.Utc(project.UpdatedAt);
            }

            return new ProjectListResponse { Projects = projects };
        }

        public async Task<ProjectCommandResult<ProjectDetail>> GetAsync(int id, CancellationToken cancellationToken = default)
        {
            var detail = await DetailAsync(id, cancellationToken);
            return detail == null ? ProjectCommandResult<ProjectDetail>.Missing() : ProjectCommandResult<ProjectDetail>.Ok(detail);
        }

        public async Task<ProjectCommandResult<ProjectDetail>> CreateAsync(ProjectWriteRequest? request, string? actor, CancellationToken cancellationToken = default)
        {
            if (!TryNormalizeProject(request, out var normalized, out var error))
            {
                return ProjectCommandResult<ProjectDetail>.Bad(error);
            }

            var now = DateTime.UtcNow;
            var project = new Project
            {
                Name = normalized.Name,
                CustomerDisplayName = normalized.CustomerDisplayName,
                Notes = normalized.Notes,
                DefaultMarkupPercent = normalized.DefaultMarkupPercent,
                UsdToInrRate = normalized.UsdToInrRate,
                ExchangeRateSourceNote = normalized.ExchangeRateSourceNote,
                TaxLabel = normalized.TaxLabel,
                CreatedDate = now,
                LastModified = now
            };
            _db.Projects.Add(project);
            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectDetail>.Ok(await DetailFromTracked(project, cancellationToken));
        }

        public async Task<ProjectCommandResult<ProjectDetail>> UpdateAsync(int id, ProjectWriteRequest? request, string? actor, CancellationToken cancellationToken = default)
        {
            if (!TryNormalizeProject(request, out var normalized, out var error))
            {
                return ProjectCommandResult<ProjectDetail>.Bad(error);
            }

            var project = await LoadAsync(id, tracking: true, cancellationToken);
            if (project == null)
            {
                return ProjectCommandResult<ProjectDetail>.Missing();
            }

            var now = DateTime.UtcNow;
            var who = NormalizeActor(actor);
            var before = project.Lines
                .SelectMany(line => line.Options.Select(option => (line, option, money: ProjectQuotes.For(project, line, option))))
                .ToList();

            var dirty = false;
            dirty |= Record(project, who, now, ProjectChangeFields.Name, project.Name, normalized.Name, customerVisible: true, line: null, option: null);
            dirty |= Record(project, who, now, ProjectChangeFields.CustomerDisplayName, project.CustomerDisplayName, normalized.CustomerDisplayName, customerVisible: false, line: null, option: null);
            dirty |= Record(project, who, now, ProjectChangeFields.Notes, project.Notes, normalized.Notes, customerVisible: false, line: null, option: null);
            dirty |= Record(project, who, now, ProjectChangeFields.MarkupPercent, MarkupText(project.DefaultMarkupPercent), MarkupText(normalized.DefaultMarkupPercent), customerVisible: false, line: null, option: null);
            dirty |= Record(project, who, now, ProjectChangeFields.UsdToInrRate, RateText(project.UsdToInrRate), RateText(normalized.UsdToInrRate), customerVisible: false, line: null, option: null);
            dirty |= Record(project, who, now, ProjectChangeFields.ExchangeRateSourceNote, project.ExchangeRateSourceNote, normalized.ExchangeRateSourceNote, customerVisible: false, line: null, option: null);
            dirty |= Record(project, who, now, ProjectChangeFields.TaxLabel, project.TaxLabel, normalized.TaxLabel, customerVisible: true, line: null, option: null);

            project.Name = normalized.Name;
            project.CustomerDisplayName = normalized.CustomerDisplayName;
            project.Notes = normalized.Notes;
            project.DefaultMarkupPercent = normalized.DefaultMarkupPercent;
            project.UsdToInrRate = normalized.UsdToInrRate;
            project.ExchangeRateSourceNote = normalized.ExchangeRateSourceNote;
            project.TaxLabel = normalized.TaxLabel;

            var priceChanges = 0;
            foreach (var (line, option, money) in before)
            {
                if (!SameMoney(money, ProjectQuotes.For(project, line, option)))
                {
                    priceChanges++;
                }
            }

            if (priceChanges > 0)
            {
                dirty |= Record(project, who, now, ProjectChangeFields.Prices, null, "Updated", customerVisible: true, line: null, option: null);
            }

            if (dirty)
            {
                project.LastModified = now;
                await _db.SaveChangesAsync(cancellationToken);
            }

            return ProjectCommandResult<ProjectDetail>.Ok(await DetailFromTracked(project, cancellationToken));
        }

        public async Task<ProjectCommandResult<ProjectMessage>> DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            var project = await LoadAsync(id, tracking: true, cancellationToken);
            if (project == null)
            {
                return ProjectCommandResult<ProjectMessage>.Missing();
            }

            _db.Projects.Remove(project);
            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectMessage>.Ok(new ProjectMessage("Deleted."));
        }

        public async Task<ProjectCommandResult<ProjectShareLinkResponse>> CreateShareAsync(int id, string? actor, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (project == null)
            {
                return ProjectCommandResult<ProjectShareLinkResponse>.Missing();
            }

            if (project.ShareTokenHash != null && project.ShareTokenRevokedAt == null)
            {
                return ProjectCommandResult<ProjectShareLinkResponse>.Clash(
                    "This project already has an active share link. Rotate it to issue a new token.");
            }

            var previous = project.ShareTokenHash == null ? "none" : "revoked";
            return await IssueShareAsync(project, actor, previous, "created", cancellationToken);
        }

        public async Task<ProjectCommandResult<ProjectShareLinkResponse>> RotateShareAsync(int id, string? actor, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (project == null)
            {
                return ProjectCommandResult<ProjectShareLinkResponse>.Missing();
            }

            var previous = project.ShareTokenHash == null
                ? "none"
                : project.ShareTokenRevokedAt == null ? "active" : "revoked";
            return await IssueShareAsync(project, actor, previous, "rotated", cancellationToken);
        }

        public async Task<ProjectCommandResult<ProjectMessage>> RevokeShareAsync(int id, string? actor, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (project == null || project.ShareTokenHash == null)
            {
                return ProjectCommandResult<ProjectMessage>.Missing();
            }

            if (project.ShareTokenRevokedAt != null)
            {
                return ProjectCommandResult<ProjectMessage>.Ok(new ProjectMessage("Revoked."));
            }

            var now = DateTime.UtcNow;
            project.ShareTokenRevokedAt = now;
            project.LastModified = now;
            Record(project, NormalizeActor(actor), now, ProjectChangeFields.ShareLink, "active", "revoked", customerVisible: false, line: null, option: null);
            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectMessage>.Ok(new ProjectMessage("Revoked."));
        }

        public async Task<PublicProjectHit?> ReadPublicAsync(string? token, bool includeBody, CancellationToken cancellationToken = default)
        {
            var computed = ProjectShareTokens.HashPresented(token);
            var row = await _db.Projects.AsNoTracking()
                .Where(project => project.ShareTokenHash == computed)
                .Select(project => new
                {
                    project.Id,
                    project.LastModified,
                    project.ShareTokenHash,
                    project.ShareTokenRevokedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            var matches = ProjectShareTokens.FixedEquals(row?.ShareTokenHash, computed);
            if (row == null || !matches || row.ShareTokenRevokedAt != null)
            {
                return null;
            }

            var updatedAt = ProjectMapper.Utc(row.LastModified);
            PublicProjectResponse? body = null;
            if (includeBody)
            {
                var project = await LoadAsync(row.Id, tracking: false, cancellationToken);
                if (project == null)
                {
                    return null;
                }

                var changes = await _db.ProjectChanges.AsNoTracking()
                    .Where(change => change.ProjectId == row.Id
                        && change.CustomerVisible
                        && PublicChangeFields.Contains(change.Field))
                    .OrderByDescending(change => change.CreatedDate)
                    .ThenByDescending(change => change.Id)
                    .Take(ProjectMapper.PublicHistoryLimit)
                    .ToListAsync(cancellationToken);
                body = ProjectMapper.ToPublic(project, changes);
                updatedAt = ProjectMapper.Utc(project.LastModified);
            }

            return new PublicProjectHit
            {
                Version = ProjectCacheValidators.Version(row.Id, updatedAt),
                UpdatedAt = updatedAt,
                Body = body
            };
        }

        private async Task<ProjectCommandResult<ProjectShareLinkResponse>> IssueShareAsync(
            Project project,
            string? actor,
            string previous,
            string action,
            CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var token = ProjectShareTokens.Create();
            project.ShareTokenHash = ProjectShareTokens.HashHex(token);
            project.ShareTokenCreatedAt = now;
            project.ShareTokenRevokedAt = null;
            project.LastModified = now;
            Record(project, NormalizeActor(actor), now, ProjectChangeFields.ShareLink, previous, action, customerVisible: false, line: null, option: null);
            await _db.SaveChangesAsync(cancellationToken);
            return ProjectCommandResult<ProjectShareLinkResponse>.Ok(new ProjectShareLinkResponse
            {
                Token = token,
                CustomerPath = ProjectShareTokens.CustomerPath(token),
                CreatedAt = now
            });
        }

        private async Task<ProjectDetail?> DetailAsync(int id, CancellationToken cancellationToken)
        {
            var project = await LoadAsync(id, tracking: false, cancellationToken);
            if (project == null)
            {
                return null;
            }

            return ProjectMapper.ToDetail(project, await AdminChangesAsync(id, cancellationToken));
        }

        private async Task<ProjectDetail> DetailFromTracked(Project project, CancellationToken cancellationToken) =>
            ProjectMapper.ToDetail(project, await AdminChangesAsync(project.Id, cancellationToken));

        private async Task<List<ProjectChange>> AdminChangesAsync(int projectId, CancellationToken cancellationToken) =>
            await _db.ProjectChanges.AsNoTracking()
                .Where(change => change.ProjectId == projectId)
                .OrderByDescending(change => change.CreatedDate)
                .ThenByDescending(change => change.Id)
                .Take(ProjectMapper.AdminHistoryLimit)
                .ToListAsync(cancellationToken);

        private async Task<Project?> LoadAsync(int id, bool tracking, CancellationToken cancellationToken)
        {
            IQueryable<Project> query = _db.Projects
                .AsSplitQuery()
                .Include(project => project.Lines).ThenInclude(line => line.Options)
                .Include(project => project.Lines).ThenInclude(line => line.FileLinks);
            if (!tracking)
            {
                query = query.AsNoTracking();
            }

            return await query.FirstOrDefaultAsync(project => project.Id == id, cancellationToken);
        }

        private static bool TryNormalizeProject(ProjectWriteRequest? request, out NormalizedProject normalized, out string error)
        {
            normalized = new NormalizedProject();
            if (request == null)
            {
                error = "A project body is required.";
                return false;
            }

            if (!TryText(request.Name, 200, "Name", required: true, out var name, out error))
            {
                return false;
            }

            if (!TryText(request.CustomerDisplayName, 200, "Customer display name", required: false, out var customer, out error))
            {
                return false;
            }

            if (!TryText(request.Notes, 8000, "Notes", required: false, out var notes, out error))
            {
                return false;
            }

            if (!TryText(request.ExchangeRateSourceNote, 500, "Exchange rate note", required: false, out var rateNote, out error))
            {
                return false;
            }

            if (!TryText(request.TaxLabel, 120, "Tax label", required: false, out var taxLabel, out error))
            {
                return false;
            }

            var markup = request.DefaultMarkupPercent ?? ProjectPricing.DefaultMarkupPercent;
            if (!ProjectPricing.IsValidMarkup(markup))
            {
                error = "Default markup must be between 0 and 1000 percent.";
                return false;
            }

            if (request.UsdToInrRate.HasValue && !ProjectPricing.IsValidRate(request.UsdToInrRate.Value))
            {
                error = "The USD to INR rate must be greater than zero.";
                return false;
            }

            normalized = new NormalizedProject
            {
                Name = name!,
                CustomerDisplayName = customer,
                Notes = notes,
                DefaultMarkupPercent = markup,
                UsdToInrRate = request.UsdToInrRate,
                ExchangeRateSourceNote = rateNote,
                TaxLabel = taxLabel
            };
            error = "";
            return true;
        }

        internal bool Record(
            Project project,
            string actor,
            DateTime now,
            string field,
            string? oldValue,
            string? newValue,
            bool customerVisible,
            ProjectLine? line,
            ProjectLineOption? option,
            string? partNumber = null,
            string? optionLabel = null)
        {
            oldValue = Clean(oldValue);
            newValue = Clean(newValue);
            if (oldValue == newValue)
            {
                return false;
            }

            var visible = customerVisible && ProjectChangeFields.CustomerVisible.Contains(field);
            _db.ProjectChanges.Add(new ProjectChange
            {
                Project = project,
                Line = line,
                Option = option,
                PartNumber = TrimTo(partNumber ?? line?.PartNumber, 128),
                OptionLabel = TrimTo(optionLabel ?? option?.Label, 200),
                Field = field,
                OldValue = TrimTo(oldValue, 4000),
                NewValue = TrimTo(newValue, 4000),
                ChangedBy = actor,
                CustomerVisible = visible,
                CreatedDate = now,
                LastModified = now
            });
            return true;
        }

        internal static string NormalizeActor(string? actor)
        {
            var text = Clean(actor);
            if (text == null)
            {
                return "Vectarr";
            }

            return text.Length <= 200 ? text : text[..200];
        }

        internal static bool TryText(string? value, int max, string label, bool required, out string? normalized, out string error)
        {
            normalized = Clean(value);
            if (required && normalized == null)
            {
                error = label + " is required.";
                return false;
            }

            if (normalized != null && normalized.Length > max)
            {
                error = label + " must be " + max + " characters or fewer.";
                return false;
            }

            error = "";
            return true;
        }

        internal static bool TryCustomerField(string? value, int max, string label, bool required, out string? normalized, out string error)
        {
            if (!TryText(value, max, label, required, out normalized, out error))
            {
                return false;
            }

            if (ProjectCustomerText.ContainsContact(normalized))
            {
                error = ProjectCustomerText.RejectionMessage(label);
                normalized = null;
                return false;
            }

            return true;
        }

        internal static string? Clean(string? value)
        {
            var text = value?.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        internal static string? TrimTo(string? value, int max)
        {
            var text = Clean(value);
            if (text == null || text.Length <= max)
            {
                return text;
            }

            return text[..max];
        }

        internal static string? MarkupText(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture);

        internal static string? RateText(decimal? value) => value?.ToString("0.######", CultureInfo.InvariantCulture);

        internal static string? CostText(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture);

        internal static bool SameMoney(ProjectMoney left, ProjectMoney right) =>
            left.UnitPriceUsd == right.UnitPriceUsd
            && left.UnitPriceInr == right.UnitPriceInr
            && left.LinePriceUsd == right.LinePriceUsd
            && left.LinePriceInr == right.LinePriceInr;

        internal static string FileSignature(ProjectLine line) =>
            string.Join("; ", line.FileLinks
                .OrderBy(file => file.SortOrder)
                .ThenBy(file => file.Id)
                .Select(file => string.IsNullOrWhiteSpace(file.Label) ? file.Url : file.Label.Trim() + " " + file.Url));

        internal void RecordPrices(Project project, ProjectLine line, ProjectLineOption option, string actor, DateTime now, ProjectMoney before, ProjectMoney after)
        {
            Record(project, actor, now, ProjectChangeFields.UnitPriceUsd, ProjectPricing.Format(before.UnitPriceUsd), ProjectPricing.Format(after.UnitPriceUsd), true, line, option);
            Record(project, actor, now, ProjectChangeFields.UnitPriceInr, ProjectPricing.Format(before.UnitPriceInr), ProjectPricing.Format(after.UnitPriceInr), true, line, option);
            Record(project, actor, now, ProjectChangeFields.LinePriceUsd, ProjectPricing.Format(before.LinePriceUsd), ProjectPricing.Format(after.LinePriceUsd), true, line, option);
            Record(project, actor, now, ProjectChangeFields.LinePriceInr, ProjectPricing.Format(before.LinePriceInr), ProjectPricing.Format(after.LinePriceInr), true, line, option);
        }

        private sealed class NormalizedProject
        {
            public string Name { get; init; } = "";
            public string? CustomerDisplayName { get; init; }
            public string? Notes { get; init; }
            public decimal DefaultMarkupPercent { get; init; }
            public decimal? UsdToInrRate { get; init; }
            public string? ExchangeRateSourceNote { get; init; }
            public string? TaxLabel { get; init; }
        }
    }
}
