using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.CoreClasses.Enums;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BidLotServices
{
    public class ContactFlagSummary
    {
        public Guid Id { get; set; }
        public string ContentType { get; set; } = "";
        public string ContentId { get; set; } = "";
        public int AuthorIdentityId { get; set; }
        public Guid? ApiKeyId { get; set; }
        public string Status { get; set; } = "";
        public List<string> Patterns { get; set; } = [];
        public string Snippet { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public int AuthorHitCount { get; set; }
    }

    public sealed class ContactFlagDetail : ContactFlagSummary
    {
        public string FullText { get; set; } = "";
        public List<ContactMatch> Matches { get; set; } = [];
    }

    public sealed class ContactFlagListResponse
    {
        public List<ContactFlagSummary> Flags { get; set; } = [];
    }

    public sealed class ModerationAuditModel
    {
        public int Id { get; set; }
        public int AdminIdentityId { get; set; }
        public string Action { get; set; } = "";
        public string? TargetType { get; set; }
        public string? TargetId { get; set; }
        public string Reason { get; set; } = "";
        public DateTime At { get; set; }
    }

    public sealed class ModerationResult
    {
        public int StatusCode { get; init; }
        public string? Code { get; init; }
        public string? Message { get; init; }
        public object? Body { get; init; }
    }

    public sealed class ContactModerationService
    {
        public const string KeyBanReason = "account_banned";
        private readonly VectarrPostgresDBContext _db;

        public ContactModerationService(VectarrPostgresDBContext db)
        {
            _db = db;
        }

        public async Task<string?> BlockCodeAsync(int identityId, Guid? apiKeyId, CancellationToken cancellationToken)
        {
            if (apiKeyId != null)
            {
                var keyBanned = await _db.BuyerApiKeys.AnyAsync(
                    key => key.PublicId == apiKeyId && key.BannedAt != null,
                    cancellationToken);
                if (keyBanned)
                {
                    return OffPlatformContactPolicy.BannedCode;
                }
            }

            var banned = await _db.AccountBans.AnyAsync(
                row => row.IdentityId == identityId && row.LiftedAt == null,
                cancellationToken);
            return banned ? OffPlatformContactPolicy.BannedCode : null;
        }

        public async Task<bool> HoldAsync(string contentType, string contentId, int authorIdentityId, Guid? apiKeyId, string? text, CancellationToken cancellationToken)
        {
            var matches = OffPlatformContactDetector.Scan(text);
            if (matches.Count == 0 || string.IsNullOrEmpty(text))
            {
                return false;
            }

            _db.ContactFlags.Add(new ContactFlag
            {
                PublicId = Guid.NewGuid(),
                ContentType = contentType,
                ContentId = contentId,
                AuthorIdentityId = authorIdentityId,
                ApiKeyId = apiKeyId,
                PatternsJson = JsonSerializer.Serialize(matches),
                Snippet = OffPlatformContactDetector.Snippet(text, matches),
                FullText = text,
                Status = "open"
            });
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task<ModerationResult> ListAsync(bool isAdmin, string? status, string? contentType, int? authorIdentityId, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Forbidden();
            }

            var query = _db.ContactFlags.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(row => row.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(contentType))
            {
                query = query.Where(row => row.ContentType == contentType);
            }

            if (authorIdentityId != null)
            {
                query = query.Where(row => row.AuthorIdentityId == authorIdentityId);
            }

            var rows = await query.OrderByDescending(row => row.CreatedDate).Take(200).ToListAsync(cancellationToken);
            var authors = rows.Select(row => row.AuthorIdentityId).Distinct().ToList();
            var counts = await _db.ContactFlags.Where(row => authors.Contains(row.AuthorIdentityId))
                .GroupBy(row => row.AuthorIdentityId)
                .Select(group => new { group.Key, Count = group.Count() })
                .ToListAsync(cancellationToken);
            var countByAuthor = counts.ToDictionary(row => row.Key, row => row.Count);
            return new ModerationResult
            {
                StatusCode = 200,
                Body = new ContactFlagListResponse
                {
                    Flags = rows.Select(row => ToSummary(row, countByAuthor.GetValueOrDefault(row.AuthorIdentityId))).ToList()
                }
            };
        }

        public async Task<ModerationResult> GetAsync(bool isAdmin, Guid id, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Forbidden();
            }

            var row = await _db.ContactFlags.AsNoTracking().FirstOrDefaultAsync(flag => flag.PublicId == id, cancellationToken);
            if (row == null)
            {
                return new ModerationResult { StatusCode = 404 };
            }

            var hits = await _db.ContactFlags.CountAsync(flag => flag.AuthorIdentityId == row.AuthorIdentityId, cancellationToken);
            var detail = new ContactFlagDetail
            {
                Id = row.PublicId,
                ContentType = row.ContentType,
                ContentId = row.ContentId,
                AuthorIdentityId = row.AuthorIdentityId,
                ApiKeyId = row.ApiKeyId,
                Status = row.Status,
                Patterns = PatternNames(row.PatternsJson),
                Snippet = row.Snippet,
                CreatedAt = DateTime.SpecifyKind(row.CreatedDate, DateTimeKind.Utc),
                AuthorHitCount = hits,
                FullText = row.FullText,
                Matches = JsonSerializer.Deserialize<List<ContactMatch>>(row.PatternsJson) ?? []
            };
            return new ModerationResult { StatusCode = 200, Body = detail };
        }

        public Task<ModerationResult> ClearAsync(bool isAdmin, int adminIdentityId, Guid id, string? reason, CancellationToken cancellationToken)
        {
            return DecideAsync(isAdmin, adminIdentityId, id, reason, "clear", publish: true, cancellationToken);
        }

        public Task<ModerationResult> RemoveAsync(bool isAdmin, int adminIdentityId, Guid id, string? reason, CancellationToken cancellationToken)
        {
            return DecideAsync(isAdmin, adminIdentityId, id, reason, "remove", publish: false, cancellationToken);
        }

        public async Task<ModerationResult> BanUserAsync(bool isAdmin, int adminIdentityId, int identityId, string? reason, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Forbidden();
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                return ReasonRequired();
            }

            var existing = await _db.AccountBans.FirstOrDefaultAsync(row => row.IdentityId == identityId && row.LiftedAt == null, cancellationToken);
            if (existing == null)
            {
                _db.AccountBans.Add(new AccountBan
                {
                    IdentityId = identityId,
                    Reason = reason.Trim(),
                    BannedByIdentityId = adminIdentityId,
                    BannedAt = DateTime.UtcNow
                });
            }

            var keys = await _db.BuyerApiKeys.Where(key => key.OwnerIdentityId == identityId && key.BannedAt == null).ToListAsync(cancellationToken);
            foreach (var key in keys)
            {
                key.BannedAt = DateTime.UtcNow;
                key.BanReason = KeyBanReason;
                key.LastModified = DateTime.UtcNow;
            }

            await WithdrawPendingBids(identityId, cancellationToken);
            Audit(adminIdentityId, "banUser", "account", identityId.ToString(), reason.Trim());
            await _db.SaveChangesAsync(cancellationToken);
            return new ModerationResult { StatusCode = 204 };
        }

        public async Task<ModerationResult> UnbanUserAsync(bool isAdmin, int adminIdentityId, int identityId, string? reason, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Forbidden();
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                return ReasonRequired();
            }

            var ban = await _db.AccountBans.FirstOrDefaultAsync(row => row.IdentityId == identityId && row.LiftedAt == null, cancellationToken);
            if (ban == null)
            {
                return new ModerationResult { StatusCode = 404, Message = "This account is not banned." };
            }

            ban.LiftedAt = DateTime.UtcNow;
            ban.LiftedByIdentityId = adminIdentityId;
            ban.LastModified = DateTime.UtcNow;
            var keys = await _db.BuyerApiKeys.Where(key => key.OwnerIdentityId == identityId && key.BanReason == KeyBanReason).ToListAsync(cancellationToken);
            foreach (var key in keys)
            {
                key.BannedAt = null;
                key.BanReason = null;
                key.LastModified = DateTime.UtcNow;
            }

            Audit(adminIdentityId, "unbanUser", "account", identityId.ToString(), reason.Trim());
            await _db.SaveChangesAsync(cancellationToken);
            return new ModerationResult { StatusCode = 204 };
        }

        public async Task<ModerationResult> BanKeyAsync(bool isAdmin, int adminIdentityId, Guid keyId, string? reason, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Forbidden();
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                return ReasonRequired();
            }

            var key = await _db.BuyerApiKeys.FirstOrDefaultAsync(row => row.PublicId == keyId, cancellationToken);
            if (key == null)
            {
                return new ModerationResult { StatusCode = 404 };
            }

            key.BannedAt = DateTime.UtcNow;
            key.BanReason = reason.Trim();
            key.LastModified = DateTime.UtcNow;
            Audit(adminIdentityId, "banKey", "apiKey", keyId.ToString("D"), reason.Trim());
            await _db.SaveChangesAsync(cancellationToken);
            return new ModerationResult { StatusCode = 204 };
        }

        public async Task<ModerationResult> UnbanKeyAsync(bool isAdmin, int adminIdentityId, Guid keyId, string? reason, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Forbidden();
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                return ReasonRequired();
            }

            var key = await _db.BuyerApiKeys.FirstOrDefaultAsync(row => row.PublicId == keyId && row.BannedAt != null, cancellationToken);
            if (key == null)
            {
                return new ModerationResult { StatusCode = 404 };
            }

            key.BannedAt = null;
            key.BanReason = null;
            key.LastModified = DateTime.UtcNow;
            Audit(adminIdentityId, "unbanKey", "apiKey", keyId.ToString("D"), reason.Trim());
            await _db.SaveChangesAsync(cancellationToken);
            return new ModerationResult { StatusCode = 204 };
        }

        public async Task<ModerationResult> AuditsAsync(bool isAdmin, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Forbidden();
            }

            var rows = await _db.ModerationAudits.AsNoTracking().OrderByDescending(row => row.CreatedDate).Take(200).ToListAsync(cancellationToken);
            return new ModerationResult
            {
                StatusCode = 200,
                Body = new { audits = rows.Select(row => new ModerationAuditModel
                {
                    Id = row.Id,
                    AdminIdentityId = row.AdminIdentityId,
                    Action = row.Action,
                    TargetType = row.TargetType,
                    TargetId = row.TargetId,
                    Reason = row.Reason,
                    At = DateTime.SpecifyKind(row.CreatedDate, DateTimeKind.Utc)
                }).ToList() }
            };
        }

        private async Task<ModerationResult> DecideAsync(bool isAdmin, int adminIdentityId, Guid id, string? reason, string action, bool publish, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Forbidden();
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                return ReasonRequired();
            }

            var flag = await _db.ContactFlags.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken);
            if (flag == null)
            {
                return new ModerationResult { StatusCode = 404 };
            }

            flag.Status = publish ? "cleared" : "removed";
            flag.LastModified = DateTime.UtcNow;
            await ApplyContentState(flag, publish ? OffPlatformContactPolicy.Published : OffPlatformContactPolicy.Removed, cancellationToken);
            Audit(adminIdentityId, action, flag.ContentType, flag.ContentId, reason.Trim());
            await _db.SaveChangesAsync(cancellationToken);
            return new ModerationResult { StatusCode = 204 };
        }

        private async Task ApplyContentState(ContactFlag flag, string reviewStatus, CancellationToken cancellationToken)
        {
            if (flag.ContentType == "message" && int.TryParse(flag.ContentId, out var messageId))
            {
                var message = await _db.Set<ChatMessage>().FirstOrDefaultAsync(row => row.Id == messageId, cancellationToken);
                if (message != null)
                {
                    message.HeldForReview = reviewStatus != OffPlatformContactPolicy.Published;
                    if (reviewStatus == OffPlatformContactPolicy.Removed)
                    {
                        message.IsRemoved = true;
                    }
                }

                return;
            }

            if (!Guid.TryParse(flag.ContentId, out var publicId))
            {
                return;
            }

            if (flag.ContentType == "lot")
            {
                var lot = await _db.BidLots.FirstOrDefaultAsync(row => row.PublicId == publicId, cancellationToken);
                if (lot != null)
                {
                    lot.ReviewStatus = reviewStatus;
                }
            }
            else if (flag.ContentType == "part")
            {
                var part = await _db.BidLotParts.FirstOrDefaultAsync(row => row.PublicId == publicId, cancellationToken);
                if (part != null)
                {
                    part.ReviewStatus = reviewStatus;
                }
            }
            else if (flag.ContentType == "question")
            {
                var question = await _db.BidLotPartQuestions.FirstOrDefaultAsync(row => row.PublicId == publicId, cancellationToken);
                if (question != null)
                {
                    question.ReviewStatus = reviewStatus;
                    question.HiddenByModerator = reviewStatus == OffPlatformContactPolicy.Removed;
                }
            }
            else if (flag.ContentType == "answer")
            {
                var answer = await _db.BidLotPartAnswers.FirstOrDefaultAsync(row => row.PublicId == publicId, cancellationToken);
                if (answer != null)
                {
                    answer.ReviewStatus = reviewStatus;
                    answer.HiddenByModerator = reviewStatus == OffPlatformContactPolicy.Removed;
                }
            }
        }

        private async Task WithdrawPendingBids(int identityId, CancellationToken cancellationToken)
        {
            var userIds = await _db.Users.Where(user => EF.Property<int>(user, "IdentityId") == identityId).Select(user => user.Id).ToListAsync(cancellationToken);
            if (userIds.Count == 0)
            {
                return;
            }

            var workshopIds = await _db.Set<Workshop>().Where(shop => userIds.Contains(shop.UserAccountId)).Select(shop => shop.Id).ToListAsync(cancellationToken);
            if (workshopIds.Count == 0)
            {
                return;
            }

            var lotBids = await _db.BidLotReceivedBids.Where(bid => bid.WorkshopId != null && workshopIds.Contains(bid.WorkshopId.Value) && bid.Status == BidLotBidStatuses.Received).ToListAsync(cancellationToken);
            foreach (var bid in lotBids)
            {
                bid.Status = BidLotBidStatuses.Withdrawn;
                bid.LastModified = DateTime.UtcNow;
            }

            var jobBids = await _db.Set<Bid>().Where(bid => workshopIds.Contains(bid.WorkshopId) && bid.Status == BidStatusEnum.Pending).ToListAsync(cancellationToken);
            foreach (var bid in jobBids)
            {
                bid.Status = BidStatusEnum.Withdrawn;
            }
        }

        private void Audit(int adminIdentityId, string action, string? targetType, string? targetId, string reason)
        {
            _db.ModerationAudits.Add(new ModerationAudit
            {
                AdminIdentityId = adminIdentityId,
                Action = action,
                TargetType = targetType,
                TargetId = targetId,
                Reason = reason
            });
        }

        private static ContactFlagSummary ToSummary(ContactFlag row, int hits)
        {
            return new ContactFlagSummary
            {
                Id = row.PublicId,
                ContentType = row.ContentType,
                ContentId = row.ContentId,
                AuthorIdentityId = row.AuthorIdentityId,
                ApiKeyId = row.ApiKeyId,
                Status = row.Status,
                Patterns = PatternNames(row.PatternsJson),
                Snippet = row.Snippet,
                CreatedAt = DateTime.SpecifyKind(row.CreatedDate, DateTimeKind.Utc),
                AuthorHitCount = hits
            };
        }

        private static List<string> PatternNames(string json)
        {
            var matches = JsonSerializer.Deserialize<List<ContactMatch>>(json) ?? [];
            return matches.Select(match => match.Pattern).Distinct().ToList();
        }

        private static ModerationResult Forbidden()
        {
            return new ModerationResult { StatusCode = 403, Message = "Vectarr admin only." };
        }

        private static ModerationResult ReasonRequired()
        {
            return new ModerationResult { StatusCode = 400, Code = "reason_required", Message = "A reason is required." };
        }
    }
}
