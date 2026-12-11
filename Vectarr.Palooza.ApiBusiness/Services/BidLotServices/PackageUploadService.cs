using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BidLotServices
{
    public sealed class PackageUploadCommandResult
    {
        public int StatusCode { get; init; }
        public PackageUploadPageModel? Page { get; init; }
        public PackageUploadValidationModel? Validation { get; init; }
        public PackageUploadAlertListResponse? Alerts { get; init; }
        public string? Message { get; init; }
        public string? Code { get; init; }
    }

    /// <summary>
    /// Buyer package uploads. A zip is validated and stored as a draft. It is not public until
    /// the buyer or a Vectarr admin publishes it.
    /// </summary>
    public sealed class PackageUploadService
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private readonly VectarrPostgresDBContext _db;
        private readonly BidLotService _lots;
        private readonly IBidLotNotifier _notifier;
        private readonly ILogger<PackageUploadService> _logger;
        private readonly PartQaService? _qa;
        private readonly ContactModerationService? _moderation;

        public PackageUploadService(
            VectarrPostgresDBContext db,
            BidLotService lots,
            IBidLotNotifier notifier,
            ILogger<PackageUploadService> logger,
            PartQaService? qa = null,
            ContactModerationService? moderation = null)
        {
            _db = db;
            _lots = lots;
            _notifier = notifier;
            _logger = logger;
            _qa = qa;
            _moderation = moderation;
        }

        public async Task<PackageUploadCommandResult> CreateAsync(int ownerIdentityId, Guid? apiKeyId, string? clientReference, string? idempotencyKey, CancellationToken cancellationToken)
        {
            var blocked = await Blocked(ownerIdentityId, apiKeyId, cancellationToken);
            if (blocked != null)
            {
                return blocked;
            }

            if (!string.IsNullOrWhiteSpace(clientReference) && clientReference.Trim().Length > BidLotLimits.MaxClientReferenceLength)
            {
                return new PackageUploadCommandResult { StatusCode = 400, Message = "clientReference is longer than 120 characters." };
            }

            if (!string.IsNullOrEmpty(idempotencyKey))
            {
                var prior = await _db.PackageUploads.FirstOrDefaultAsync(
                    row => row.OwnerIdentityId == ownerIdentityId && row.IdempotencyKey == idempotencyKey && !row.IsRemoved,
                    cancellationToken);
                if (prior != null)
                {
                    var replay = ToPage(prior);
                    replay.Replayed = true;
                    return new PackageUploadCommandResult { StatusCode = 200, Page = replay };
                }
            }

            var upload = new PackageUpload
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = ownerIdentityId,
                Status = PackageUploadStatuses.Draft,
                Outcome = PackageUploadOutcomes.Pending,
                ClientReference = string.IsNullOrWhiteSpace(clientReference) ? null : clientReference.Trim(),
                IdempotencyKey = string.IsNullOrEmpty(idempotencyKey) ? null : idempotencyKey
            };
            _db.PackageUploads.Add(upload);
            await _db.SaveChangesAsync(cancellationToken);
            return new PackageUploadCommandResult { StatusCode = 201, Page = ToPage(upload) };
        }

        public async Task<PackageUploadCommandResult> AcceptArchiveAsync(
            int ownerIdentityId,
            Guid? apiKeyId,
            Guid uploadId,
            BidLotZipInspection inspection,
            IReadOnlyList<BidLotSubmitFile> files,
            CancellationToken cancellationToken)
        {
            var blocked = await Blocked(ownerIdentityId, apiKeyId, cancellationToken);
            if (blocked != null)
            {
                return blocked;
            }

            var upload = await Owned(ownerIdentityId, uploadId, cancellationToken);
            if (upload == null)
            {
                return new PackageUploadCommandResult { StatusCode = 404 };
            }

            if (upload.Status == PackageUploadStatuses.Published || !string.IsNullOrWhiteSpace(upload.LotPublicIds))
            {
                return new PackageUploadCommandResult
                {
                    StatusCode = 409,
                    Message = "This upload already has a package. Create a new upload to send another zip."
                };
            }

            var report = PackageUploadValidator.CheckZip(inspection);
            StoreReport(upload, report);

            if (!report.HasErrors)
            {
                var ids = await _lots.CreateDraftLotsAsync(new BidLotSubmitRequest
                {
                    OwnerIdentityId = ownerIdentityId,
                    ApiKeyId = apiKeyId,
                    LotStatus = BidLotStatuses.Draft,
                    ManifestText = inspection.ManifestText,
                    ManifestFormat = inspection.ManifestFormat,
                    CatalogText = inspection.LotsCatalogText,
                    LotJsonText = inspection.LotJsonText,
                    AlternateManifestText = inspection.AlternateManifestText,
                    Files = files
                }, report.Assembly, cancellationToken);
                upload.LotPublicIds = string.Join(",", ids);
            }

            await ReplaceAlertAsync(upload, report, cancellationToken);
            upload.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await _notifier.PublishAsync(ownerIdentityId, "upload.validated", WebhookData(upload, report), cancellationToken);
            _logger.LogInformation(
                "Package upload {UploadId} validated for identity {IdentityId}: {Outcome}, {Lots} lots, {Errors} errors, {Warnings} warnings.",
                upload.PublicId, ownerIdentityId, report.Outcome, report.Counts.LotCount, report.Counts.ErrorCount, report.Counts.WarningCount);
            return new PackageUploadCommandResult { StatusCode = 200, Validation = ToValidation(upload) };
        }

        public async Task<PackageUploadCommandResult> GetAsync(int ownerIdentityId, Guid uploadId, CancellationToken cancellationToken)
        {
            var upload = await Owned(ownerIdentityId, uploadId, cancellationToken);
            if (upload == null)
            {
                return new PackageUploadCommandResult { StatusCode = 404 };
            }

            return new PackageUploadCommandResult { StatusCode = 200, Page = ToPage(upload) };
        }

        public async Task<PackageUploadCommandResult> GetValidationAsync(int ownerIdentityId, Guid uploadId, CancellationToken cancellationToken)
        {
            var upload = await Owned(ownerIdentityId, uploadId, cancellationToken);
            if (upload == null)
            {
                return new PackageUploadCommandResult { StatusCode = 404 };
            }

            return new PackageUploadCommandResult { StatusCode = 200, Validation = ToValidation(upload) };
        }

        public async Task<PackageUploadCommandResult> PublishAsync(int? ownerIdentityId, Guid uploadId, string publishedBy, CancellationToken cancellationToken)
        {
            var upload = ownerIdentityId.HasValue
                ? await Owned(ownerIdentityId.Value, uploadId, cancellationToken)
                : await _db.PackageUploads.FirstOrDefaultAsync(row => row.PublicId == uploadId && !row.IsRemoved, cancellationToken);
            if (upload == null)
            {
                return new PackageUploadCommandResult { StatusCode = 404 };
            }

            if (ownerIdentityId.HasValue)
            {
                var blocked = await Blocked(ownerIdentityId.Value, null, cancellationToken);
                if (blocked != null)
                {
                    return blocked;
                }
            }

            if (upload.Status == PackageUploadStatuses.Published)
            {
                return new PackageUploadCommandResult { StatusCode = 200, Page = ToPage(upload) };
            }

            if (upload.Outcome is not (PackageUploadOutcomes.Valid or PackageUploadOutcomes.ValidWithWarnings))
            {
                return new PackageUploadCommandResult
                {
                    StatusCode = 409,
                    Message = "This package is not ready to publish. Read the validation and send a corrected zip."
                };
            }

            var ids = ParseIds(upload.LotPublicIds);
            var lots = await _db.BidLots.Include(lot => lot.Parts)
                .Where(lot => ids.Contains(lot.PublicId) && !lot.IsRemoved)
                .ToListAsync(cancellationToken);
            var now = DateTime.UtcNow;
            foreach (var lot in lots)
            {
                if (lot.Status == BidLotStatuses.Draft)
                {
                    lot.Status = BidLotStatuses.Open;
                }

                foreach (var part in lot.Parts.Where(part => !part.IsRemoved && part.Status == BidLotStatuses.Draft))
                {
                    part.Status = BidLotStatuses.Open;
                    part.LastModified = now;
                }

                lot.PublishedAt ??= now;
                lot.LastModified = now;
            }

            upload.Status = PackageUploadStatuses.Published;
            upload.PublishedAt = now;
            upload.PublishedBy = publishedBy;
            upload.LastModified = now;
            await _db.SaveChangesAsync(cancellationToken);
            if (_qa != null)
            {
                foreach (var lot in lots)
                {
                    await _qa.RecordPublishedAsync(lot.Id, cancellationToken);
                }
            }

            _logger.LogInformation("Package upload {UploadId} published by {Actor}.", upload.PublicId, publishedBy);
            return new PackageUploadCommandResult { StatusCode = 200, Page = ToPage(upload) };
        }

        public async Task<PackageUploadCommandResult> ListAlertsAsync(string? status, CancellationToken cancellationToken)
        {
            var query = _db.PackageUploadAlerts.AsNoTracking().Include(row => row.PackageUpload).Where(row => !row.IsRemoved);
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(row => row.Status == status);
            }

            var rows = await query.OrderByDescending(row => row.CreatedDate).Take(200).ToListAsync(cancellationToken);
            return new PackageUploadCommandResult
            {
                StatusCode = 200,
                Alerts = new PackageUploadAlertListResponse
                {
                    Alerts = rows.Select(ToAlert).ToList()
                }
            };
        }

        public async Task<bool> AcknowledgeAlertAsync(Guid alertId, CancellationToken cancellationToken)
        {
            var alert = await _db.PackageUploadAlerts.FirstOrDefaultAsync(row => row.PublicId == alertId && !row.IsRemoved, cancellationToken);
            if (alert == null)
            {
                return false;
            }

            alert.Status = PackageUploadAlertStatuses.Acknowledged;
            alert.AcknowledgedAt = DateTime.UtcNow;
            alert.LastModified = alert.AcknowledgedAt.Value;
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }

        private static void StoreReport(PackageUpload upload, PackageUploadReport report)
        {
            upload.Outcome = report.Outcome;
            upload.LotCount = report.Counts.LotCount;
            upload.PartCount = report.Counts.PartCount;
            upload.PieceCount = report.Counts.PieceCount;
            upload.PartFileCount = report.Counts.PartFileCount;
            upload.ReferenceFileCount = report.Counts.ReferenceFileCount;
            upload.ErrorCount = report.Counts.ErrorCount;
            upload.WarningCount = report.Counts.WarningCount;
            upload.ValidatedAt = DateTime.UtcNow;
            upload.ReportJson = JsonSerializer.Serialize(new StoredReport
            {
                Errors = report.Errors,
                Warnings = report.Warnings,
                Lots = report.Lots
            }, Json);
        }

        private async Task ReplaceAlertAsync(PackageUpload upload, PackageUploadReport report, CancellationToken cancellationToken)
        {
            var prior = await _db.PackageUploadAlerts
                .Where(row => row.PackageUploadId == upload.Id && !row.IsRemoved && row.Status == PackageUploadAlertStatuses.Open)
                .ToListAsync(cancellationToken);
            foreach (var alert in prior)
            {
                alert.IsRemoved = true;
                alert.LastModified = DateTime.UtcNow;
            }

            if (report.Counts.ErrorCount == 0 && report.Counts.WarningCount == 0)
            {
                return;
            }

            var summary = PackageUploadValidator.Summary(report.Counts, report.Outcome);
            if (summary.Length > 500)
            {
                summary = summary[..500];
            }

            _db.PackageUploadAlerts.Add(new PackageUploadAlert
            {
                PublicId = Guid.NewGuid(),
                PackageUploadId = upload.Id,
                OwnerIdentityId = upload.OwnerIdentityId,
                Outcome = report.Outcome,
                ErrorCount = report.Counts.ErrorCount,
                WarningCount = report.Counts.WarningCount,
                Summary = summary,
                Status = PackageUploadAlertStatuses.Open
            });
        }

        private static object WebhookData(PackageUpload upload, PackageUploadReport report)
        {
            return new
            {
                uploadId = upload.PublicId,
                outcome = report.Outcome,
                counts = new
                {
                    lotCount = report.Counts.LotCount,
                    partCount = report.Counts.PartCount,
                    pieceCount = report.Counts.PieceCount,
                    partFileCount = report.Counts.PartFileCount,
                    referenceFileCount = report.Counts.ReferenceFileCount,
                    errorCount = report.Counts.ErrorCount,
                    warningCount = report.Counts.WarningCount
                },
                errors = report.Errors.Take(50).Select(IssueView).ToList(),
                warnings = report.Warnings.Take(50).Select(IssueView).ToList()
            };
        }

        private static object IssueView(BidLotIssue issue)
        {
            return new
            {
                severity = issue.Severity,
                code = issue.Code,
                row = issue.Row,
                partNumber = issue.PartNumber,
                file = issue.File,
                message = issue.Message
            };
        }

        private async Task<PackageUpload?> Owned(int ownerIdentityId, Guid uploadId, CancellationToken cancellationToken)
        {
            return await _db.PackageUploads.FirstOrDefaultAsync(
                row => row.PublicId == uploadId && row.OwnerIdentityId == ownerIdentityId && !row.IsRemoved,
                cancellationToken);
        }

        private async Task<PackageUploadCommandResult?> Blocked(int identityId, Guid? apiKeyId, CancellationToken cancellationToken)
        {
            if (_moderation == null)
            {
                return null;
            }

            var code = await _moderation.BlockCodeAsync(identityId, apiKeyId, cancellationToken);
            if (code == null)
            {
                return null;
            }

            return new PackageUploadCommandResult
            {
                StatusCode = 403,
                Code = code,
                Message = OffPlatformContactPolicy.BannedMessage
            };
        }

        private static PackageUploadPageModel ToPage(PackageUpload upload)
        {
            var stored = ReadReport(upload.ReportJson);
            return new PackageUploadPageModel
            {
                UploadId = upload.PublicId,
                Status = upload.Status,
                Outcome = upload.Outcome,
                Title = "Package upload",
                ClientReference = upload.ClientReference,
                Summary = upload.Outcome == PackageUploadOutcomes.Pending
                    ? "Waiting for a zip."
                    : PackageUploadValidator.Summary(CountsOf(upload), upload.Outcome),
                Counts = CountsOf(upload),
                Lots = stored.Lots,
                BidLotIds = ParseIds(upload.LotPublicIds),
                PublishedAt = upload.PublishedAt.HasValue ? DateTime.SpecifyKind(upload.PublishedAt.Value, DateTimeKind.Utc) : null,
                PublishedBy = upload.PublishedBy,
                CreatedAt = DateTime.SpecifyKind(upload.CreatedDate, DateTimeKind.Utc),
                ValidatedAt = upload.ValidatedAt.HasValue ? DateTime.SpecifyKind(upload.ValidatedAt.Value, DateTimeKind.Utc) : null
            };
        }

        private static PackageUploadValidationModel ToValidation(PackageUpload upload)
        {
            var page = ToPage(upload);
            var stored = ReadReport(upload.ReportJson);
            return new PackageUploadValidationModel
            {
                UploadId = page.UploadId,
                Status = page.Status,
                Outcome = page.Outcome,
                Title = page.Title,
                ClientReference = page.ClientReference,
                Summary = page.Summary,
                Counts = page.Counts,
                Lots = page.Lots,
                BidLotIds = page.BidLotIds,
                PublishedAt = page.PublishedAt,
                PublishedBy = page.PublishedBy,
                CreatedAt = page.CreatedAt,
                ValidatedAt = page.ValidatedAt,
                Errors = stored.Errors,
                Warnings = stored.Warnings
            };
        }

        private static PackageUploadCounts CountsOf(PackageUpload upload)
        {
            return new PackageUploadCounts
            {
                LotCount = upload.LotCount,
                PartCount = upload.PartCount,
                PieceCount = upload.PieceCount,
                PartFileCount = upload.PartFileCount,
                ReferenceFileCount = upload.ReferenceFileCount,
                ErrorCount = upload.ErrorCount,
                WarningCount = upload.WarningCount
            };
        }

        private static StoredReport ReadReport(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new StoredReport();
            }

            return JsonSerializer.Deserialize<StoredReport>(json, Json) ?? new StoredReport();
        }

        private static List<Guid> ParseIds(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return [];
            }

            return text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(value => Guid.TryParse(value, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToList();
        }

        private static PackageUploadAlertModel ToAlert(PackageUploadAlert alert)
        {
            var uploadId = alert.PackageUpload?.PublicId ?? Guid.Empty;
            return new PackageUploadAlertModel
            {
                Id = alert.PublicId,
                UploadId = uploadId,
                OwnerIdentityId = alert.OwnerIdentityId,
                Outcome = alert.Outcome,
                ErrorCount = alert.ErrorCount,
                WarningCount = alert.WarningCount,
                Summary = alert.Summary,
                Status = alert.Status,
                CreatedAt = DateTime.SpecifyKind(alert.CreatedDate, DateTimeKind.Utc)
            };
        }

        private sealed class StoredReport
        {
            public List<BidLotIssue> Errors { get; set; } = [];
            public List<BidLotIssue> Warnings { get; set; } = [];
            public List<PackageUploadLotModel> Lots { get; set; } = [];
        }
    }
}
