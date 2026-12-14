using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BidLotServices
{
    public sealed class BidLotSubmitFile
    {
        public string RelativePath { get; init; } = "";
        public long Length { get; init; }
        public string Sha256 { get; init; } = "";
        public Func<Stream>? Open { get; init; }
    }

    public sealed class BidLotSubmitRequest
    {
        public int OwnerIdentityId { get; init; }
        public Guid? ApiKeyId { get; init; }
        public bool DryRun { get; init; }
        public string? IdempotencyKey { get; init; }
        public string Route { get; init; } = "POST /api/bid-lots/bulk";
        public string? ManifestText { get; init; }
        public string? ManifestFormat { get; init; }
        public string? CatalogText { get; init; }
        public string? LotJsonText { get; init; }
        public string? AlternateManifestText { get; init; }
        public string LotStatus { get; init; } = BidLotStatuses.Open;
        public BidLotManifestDocument? FormDefaults { get; init; }
        public IReadOnlyList<BidLotSubmitFile> Files { get; init; } = [];
    }

    public sealed class BidLotCommandResult
    {
        public int StatusCode { get; init; }
        public BidLotBulkResult? Bulk { get; init; }
        public BidLotBuyerModel? Lot { get; init; }
        /// <summary>Shop place/update/withdraw response. Never a buyer lot.</summary>
        public ShopBidView? Shop { get; init; }
        public string? Message { get; init; }
        public string? Code { get; init; }
        public string? ETag { get; init; }
        public bool NotModified { get; init; }
    }

    public sealed class BidLotService
    {
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private readonly VectarrPostgresDBContext _db;
        private readonly IBidLotFileStore _files;
        private readonly ILogger<BidLotService> _logger;
        private readonly IBidLotNotifier? _notifier;
        private readonly BidReceivedMailer? _mailer;
        private readonly PartQaService? _qa;
        private readonly ContactModerationService? _moderation;
        private readonly BuyerMarkupOptions _pricing;

        public BidLotService(VectarrPostgresDBContext db, IBidLotFileStore files, ILogger<BidLotService> logger, IBidLotNotifier? notifier = null, BidReceivedMailer? mailer = null, PartQaService? qa = null, ContactModerationService? moderation = null, BuyerMarkupOptions? pricing = null)
        {
            _db = db;
            _files = files;
            _logger = logger;
            _notifier = notifier;
            _mailer = mailer;
            _qa = qa;
            _moderation = moderation;
            _pricing = pricing ?? new BuyerMarkupOptions();
        }

        public async Task<BidLotCommandResult> SubmitAsync(BidLotSubmitRequest request, CancellationToken cancellationToken)
        {
            var blocked = await Blocked(request.OwnerIdentityId, request.ApiKeyId, cancellationToken);
            if (blocked != null)
            {
                return blocked;
            }

            var incoming = request.Files.Select(file => new BidLotIncomingFile
            {
                RelativePath = file.RelativePath,
                FileName = Path.GetFileName(file.RelativePath.Replace('\\', '/')),
                Length = file.Length,
                Sha256 = file.Sha256
            }).ToList();
            var assembly = BidLotAssembler.Assemble(
                request.ManifestText,
                request.ManifestFormat,
                request.CatalogText,
                request.LotJsonText,
                request.FormDefaults,
                incoming,
                request.AlternateManifestText);
            var bulk = Report(assembly, request.DryRun);

            if (!request.DryRun && !string.IsNullOrEmpty(request.IdempotencyKey))
            {
                var record = await _db.ApiIdempotencyRecords.FirstOrDefaultAsync(
                    row => row.OwnerIdentityId == request.OwnerIdentityId
                        && row.Route == request.Route
                        && row.Key == request.IdempotencyKey
                        && !row.IsRemoved,
                    cancellationToken);
                var decision = IdempotencyRules.Decide(record?.RequestHash, assembly.RequestHash ?? "");
                if (decision == IdempotencyRules.Decision.Conflict)
                {
                    return new BidLotCommandResult
                    {
                        StatusCode = 409,
                        Message = "Idempotency-Key was already used for a different request."
                    };
                }

                if (decision == IdempotencyRules.Decision.Replay && record != null)
                {
                    var replayed = await LoadOwnedAsync(request.OwnerIdentityId, ParseIds(record.LotPublicIds), cancellationToken);
                    return Replay(replayed, bulk);
                }
            }

            var references = assembly.Lots
                .Select(lot => lot.ClientReference)
                .Where(reference => !string.IsNullOrWhiteSpace(reference))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            var existing = references.Count == 0
                ? []
                : await Owned(request.OwnerIdentityId)
                    .Where(lot => lot.ClientReference != null && references.Contains(lot.ClientReference))
                    .ToListAsync(cancellationToken);

            foreach (var lot in assembly.Lots)
            {
                if (string.IsNullOrWhiteSpace(lot.ClientReference))
                {
                    continue;
                }

                var prior = existing.FirstOrDefault(row =>
                    string.Equals(row.ClientReference, lot.ClientReference, StringComparison.Ordinal));
                if (prior == null)
                {
                    continue;
                }

                if (!string.Equals(prior.ManifestHash, assembly.RequestHash, StringComparison.Ordinal))
                {
                    if (request.DryRun)
                    {
                        bulk.Valid = false;
                        bulk.Issues.Add(new BidLotIssue
                        {
                            Severity = BidLotIssueSeverity.Error,
                            Code = "conflict",
                            Message = "clientReference \"" + lot.ClientReference + "\" already belongs to a different bid lot."
                        });
                        bulk.Summary.ErrorCount++;
                        continue;
                    }

                    return new BidLotCommandResult
                    {
                        StatusCode = 409,
                        Message = "clientReference \"" + lot.ClientReference + "\" already belongs to a different bid lot.",
                        Lot = null
                    };
                }
            }

            if (request.DryRun || assembly.HasErrors || bulk.Issues.Exists(issue => issue.Severity == BidLotIssueSeverity.Error))
            {
                bulk.Valid = !bulk.Issues.Exists(issue => issue.Severity == BidLotIssueSeverity.Error);
                return new BidLotCommandResult
                {
                    StatusCode = request.DryRun ? 200 : 422,
                    Bulk = bulk
                };
            }

            var toCreate = assembly.Lots.Where(lot => existing.All(row =>
                !string.Equals(row.ClientReference, lot.ClientReference, StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(lot.ClientReference))).ToList();
            var created = new List<BidLot>();
            foreach (var document in toCreate)
            {
                created.Add(await PersistLotAsync(request, document, assembly, cancellationToken));
            }

            if (!string.IsNullOrEmpty(request.IdempotencyKey))
            {
                var ids = existing.Select(lot => lot.PublicId).Concat(created.Select(lot => lot.PublicId));
                _db.ApiIdempotencyRecords.Add(new ApiIdempotencyRecord
                {
                    OwnerIdentityId = request.OwnerIdentityId,
                    Key = request.IdempotencyKey,
                    Route = request.Route,
                    RequestHash = assembly.RequestHash ?? "",
                    LotPublicIds = string.Join(",", ids)
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
            if (_moderation != null)
            {
                foreach (var lot in created)
                {
                    await ScreenLotAsync(lot, request, cancellationToken);
                }
            }

            var all = await LoadOwnedAsync(
                request.OwnerIdentityId,
                existing.Select(lot => lot.PublicId).Concat(created.Select(lot => lot.PublicId)).ToList(),
                cancellationToken);
            bulk.Valid = true;
            bulk.Created = created.Count > 0;
            bulk.Replayed = existing.Count > 0;
            bulk.Lots = all.Select(BidLotMapper.ToBuyer).ToList();
            bulk.Lot = bulk.Lots.Count == 1 ? bulk.Lots[0] : null;
            _logger.LogInformation("Bid lot upload for identity {IdentityId} created {Created} and replayed {Replayed}.",
                request.OwnerIdentityId, created.Count, existing.Count);
            return new BidLotCommandResult
            {
                StatusCode = created.Count > 0 ? 201 : 200,
                Bulk = bulk
            };
        }

        public async Task<BidLotCommandResult> GetAsync(int ownerIdentityId, Guid publicId, string? ifNoneMatch, DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var lot = await LoadOwnedAsync(ownerIdentityId, publicId, cancellationToken);
            if (lot == null)
            {
                return new BidLotCommandResult { StatusCode = 404 };
            }

            var updated = BidLotMapper.UpdatedAt(lot);
            var etag = BidLotEtag.Format(lot.PublicId, updated);
            if (BidLotEtag.IsNotModified(ifNoneMatch, etag, updatedSince, updated))
            {
                return new BidLotCommandResult { StatusCode = 304, ETag = etag, NotModified = true };
            }

            return new BidLotCommandResult
            {
                StatusCode = 200,
                Lot = BidLotMapper.ToBuyer(lot),
                ETag = etag
            };
        }

        public async Task<(int StatusCode, BidLotListResponse? Body, string ETag, bool NotModified)> ListPageAsync(
            int ownerIdentityId, DateTime? updatedSince, string? ifNoneMatch, int page, int pageSize, CancellationToken cancellationToken)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize < 1 ? 25 : Math.Min(pageSize, 100);
            var lots = await WithChildren(Owned(ownerIdentityId)).OrderByDescending(lot => lot.LastModified).ToListAsync(cancellationToken);
            var newest = lots.Count == 0 ? (DateTime?)null : lots.Max(BidLotMapper.UpdatedAt);
            var etag = BidLotEtag.FormatList(newest, lots.Count);
            if (BidLotEtag.IsNotModified(ifNoneMatch, etag, null, newest ?? DateTime.MinValue)
                || (updatedSince.HasValue && (newest == null || newest <= SpecifyUtc(updatedSince.Value))))
            {
                if (!string.IsNullOrWhiteSpace(ifNoneMatch) || updatedSince.HasValue)
                {
                    return (304, null, etag, true);
                }
            }

            if (updatedSince.HasValue)
            {
                var since = SpecifyUtc(updatedSince.Value);
                lots = lots.Where(lot => BidLotMapper.UpdatedAt(lot) > since).ToList();
            }

            return (200, new BidLotListResponse
            {
                Page = page,
                PageSize = pageSize,
                Lots = lots.Skip((page - 1) * pageSize).Take(pageSize).Select(BidLotMapper.ToSummary).ToList()
            }, etag, false);
        }

        public async Task<BidLotCommandResult> CancelAsync(int ownerIdentityId, Guid publicId, CancellationToken cancellationToken)
        {
            var lot = await LoadOwnedAsync(ownerIdentityId, publicId, cancellationToken);
            if (lot == null)
            {
                return new BidLotCommandResult { StatusCode = 404 };
            }

            var now = DateTime.UtcNow;
            lot.Status = BidLotStatuses.Cancelled;
            lot.LastModified = now;
            foreach (var part in lot.Parts.Where(part => !part.IsRemoved && part.Status == BidLotStatuses.Open))
            {
                part.Status = BidLotStatuses.Cancelled;
                part.LastModified = now;
            }

            await _db.SaveChangesAsync(cancellationToken);
            if (_notifier != null)
            {
                await _notifier.PublishAsync(ownerIdentityId, "lot.status_changed", new { lotId = lot.PublicId, status = BidLotStatuses.Cancelled }, cancellationToken);
            }

            return new BidLotCommandResult { StatusCode = 200, Lot = BidLotMapper.ToBuyer(lot) };
        }

        public async Task<PublicBidLotListResponse> ListPublicAsync(CancellationToken cancellationToken)
        {
            var lots = await WithChildren(_db.BidLots.AsNoTracking())
                .Where(lot => lot.PublishedAt != null && !lot.IsRemoved && lot.Status == BidLotStatuses.Open)
                .ToListAsync(cancellationToken);
            var now = DateTime.UtcNow;
            return new PublicBidLotListResponse
            {
                Lots = lots
                    .SelectMany(lot => lot.Parts.Where(part => !part.IsRemoved && part.Status == BidLotStatuses.Open
                            && part.ReviewStatus == OffPlatformContactPolicy.Published
                            && lot.ReviewStatus == OffPlatformContactPolicy.Published
                            && Vectarr.Palooza.Classes.Jobs.BidDeadline.IsOpen(part.BidDeadlineUtc ?? lot.BidDeadlineUtc, now))
                        .Select(part => BidLotMapper.ToPublic(lot, part)))
                    .OrderBy(card => card.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(card => card.Id, StringComparer.Ordinal)
                    .ToList()
            };
        }

        public async Task<PublicBidLotCard?> GetPublicAsync(string id, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(id, out var publicId))
            {
                return null;
            }

            var part = await _db.BidLotParts.AsNoTracking()
                .Include(row => row.BidLot)
                .FirstOrDefaultAsync(row => row.PublicId == publicId && !row.IsRemoved, cancellationToken);
            if (part?.BidLot == null || part.BidLot.IsRemoved || part.BidLot.PublishedAt == null
                || part.ReviewStatus != OffPlatformContactPolicy.Published
                || part.BidLot.ReviewStatus != OffPlatformContactPolicy.Published)
            {
                return null;
            }

            return BidLotMapper.ToPublic(part.BidLot, part);
        }

        public async Task<BidLotCommandResult> SetDeadlineAsync(int ownerIdentityId, Guid publicId, DateTime? bidDeadlineUtc, CancellationToken cancellationToken)
        {
            var lot = await LoadOwnedAsync(ownerIdentityId, publicId, cancellationToken);
            if (lot == null)
            {
                return new BidLotCommandResult { StatusCode = 404 };
            }

            lot.BidDeadlineUtc = bidDeadlineUtc;
            lot.DeadlineNotifiedAt = null;
            lot.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            if (_qa != null)
            {
                await _qa.RecordDeadlineAsync(lot.Id, bidDeadlineUtc, cancellationToken);
            }

            if (_notifier != null)
            {
                await _notifier.PublishAsync(ownerIdentityId, "lot.status_changed", new { lotId = lot.PublicId, bidDeadline = bidDeadlineUtc, status = lot.Status }, cancellationToken);
            }

            return new BidLotCommandResult { StatusCode = 200, Lot = BidLotMapper.ToBuyer(lot) };
        }

        public async Task<Guid?> RecordReceivedBidAsync(Guid lotId, Guid partId, decimal? amount, string? currency, int? leadDays, string? notes, CancellationToken cancellationToken, decimal? estimatedShipping = null)
        {
            var lot = await WithChildren(_db.BidLots).FirstOrDefaultAsync(row => row.PublicId == lotId && !row.IsRemoved, cancellationToken);
            var part = lot?.Parts.FirstOrDefault(row => row.PublicId == partId && !row.IsRemoved);
            if (lot == null || part == null)
            {
                return null;
            }

            var bid = new BidLotReceivedBid
            {
                PublicId = Guid.NewGuid(),
                Status = BidLotBidStatuses.Received,
                Currency = currency,
                LeadDays = leadDays,
                EstimatedShipping = estimatedShipping,
                Notes = notes,
                ReceivedAt = DateTime.UtcNow
            };
            ApplyShopPrice(bid, amount);
            part.Bids.Add(bid);
            part.LastModified = DateTime.UtcNow;
            lot.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            if (_qa != null)
            {
                await _qa.RecordBidAsync(part.Id, part.Bids.Count(row => !row.IsRemoved), cancellationToken);
            }

            if (_notifier != null)
            {
                await _notifier.PublishAsync(lot.OwnerIdentityId, "bid.received", new
                {
                    lotId = lot.PublicId,
                    partId = part.PublicId,
                    bidId = bid.PublicId,
                    amount = bid.Amount,
                    currency,
                    leadTimeDays = leadDays,
                    estimatedShipping
                }, cancellationToken);
            }

            if (_mailer != null)
            {
                var email = await _db.Set<Identity>().Where(row => row.Id == lot.OwnerIdentityId).Select(row => row.EmailAddress).FirstOrDefaultAsync(cancellationToken);
                await _mailer.NotifyAsync(email, part.PartNumber, lot.Name, cancellationToken);
            }

            return bid.PublicId;
        }

        public async Task<BidLotCommandResult> AcceptBidAsync(int ownerIdentityId, Guid lotId, Guid partId, Guid bidId, CancellationToken cancellationToken)
        {
            var lot = await LoadOwnedAsync(ownerIdentityId, lotId, cancellationToken);
            var part = lot?.Parts.FirstOrDefault(row => row.PublicId == partId && !row.IsRemoved);
            var bid = part?.Bids.FirstOrDefault(row => row.PublicId == bidId && !row.IsRemoved);
            if (lot == null || part == null || bid == null || lot.OwnerIdentityId != ownerIdentityId)
            {
                return new BidLotCommandResult { StatusCode = 404 };
            }

            if (bid.Status == BidLotBidStatuses.Declined)
            {
                return new BidLotCommandResult { StatusCode = 400, Message = "A declined bid cannot be awarded." };
            }

            var now = DateTime.UtcNow;
            bid.Status = BidLotBidStatuses.Awarded;
            bid.LastModified = now;
            part.Status = BidLotStatuses.Awarded;
            part.LastModified = now;
            lot.LastModified = now;
            await _db.SaveChangesAsync(cancellationToken);
            if (_qa != null)
            {
                await _qa.RecordAwardedAsync(part.Id, cancellationToken);
            }

            if (_notifier != null)
            {
                await _notifier.PublishAsync(ownerIdentityId, "bid.accepted", new { lotId = lot.PublicId, partId = part.PublicId, bidId = bid.PublicId }, cancellationToken);
                await _notifier.PublishAsync(ownerIdentityId, "lot.status_changed", new { lotId = lot.PublicId, partId = part.PublicId, status = BidLotStatuses.Awarded }, cancellationToken);
            }

            return new BidLotCommandResult { StatusCode = 200, Lot = BidLotMapper.ToBuyer(lot) };
        }

        public async Task<bool> SetPublishedAsync(Guid publicId, bool publish, CancellationToken cancellationToken)
        {
            var lot = await _db.BidLots.FirstOrDefaultAsync(row => row.PublicId == publicId && !row.IsRemoved, cancellationToken);
            if (lot == null)
            {
                return false;
            }

            lot.PublishedAt = publish ? lot.PublishedAt ?? DateTime.UtcNow : null;
            lot.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            if (publish && _qa != null)
            {
                await _qa.RecordPublishedAsync(lot.Id, cancellationToken);
            }

            return true;
        }

        public async Task<BidLotCommandResult> PlaceBidAsync(int shopIdentityId, Guid? apiKeyId, Guid partId, decimal? amount, string? notes, CancellationToken cancellationToken, int? leadTimeDays = null, decimal? estimatedShipping = null)
        {
            var shop = await RequireShopAsync(shopIdentityId, apiKeyId, cancellationToken);
            if (shop.Error != null)
            {
                return shop.Error;
            }

            var part = await _db.BidLotParts.Include(row => row.BidLot).Include(row => row.Bids)
                .FirstOrDefaultAsync(row => row.PublicId == partId && !row.IsRemoved, cancellationToken);
            if (part?.BidLot == null || part.BidLot.PublishedAt == null || part.ReviewStatus != OffPlatformContactPolicy.Published)
            {
                return new BidLotCommandResult { StatusCode = 404 };
            }

            var bid = new BidLotReceivedBid
            {
                PublicId = Guid.NewGuid(),
                Status = BidLotBidStatuses.Received,
                LeadDays = leadTimeDays,
                EstimatedShipping = estimatedShipping,
                Notes = notes,
                WorkshopId = shop.WorkshopId,
                ReceivedAt = DateTime.UtcNow
            };
            ApplyShopPrice(bid, amount);
            var held = false;
            if (_moderation != null && await _moderation.HoldAsync("bid", bid.PublicId.ToString("D"), shopIdentityId, apiKeyId, notes, cancellationToken))
            {
                bid.Notes = null;
                held = true;
            }

            part.Bids.Add(bid);
            part.LastModified = DateTime.UtcNow;
            part.BidLot.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            if (_qa != null)
            {
                await _qa.RecordBidAsync(part.Id, part.Bids.Count(row => !row.IsRemoved), cancellationToken);
            }

            return new BidLotCommandResult
            {
                StatusCode = 201,
                Code = held ? OffPlatformContactPolicy.UnderReviewCode : null,
                Message = held ? "Your bid was saved. The note is under review and is not public." : null,
                Shop = BidLotMapper.ToShop(part.BidLot, part, shop.WorkshopId)
            };
        }

        public async Task<BidLotCommandResult> UpdateBidAsync(int shopIdentityId, Guid? apiKeyId, Guid partId, Guid bidId, decimal? amount, int? leadTimeDays, decimal? estimatedShipping, bool shippingSet, string? notes, CancellationToken cancellationToken)
        {
            var shop = await RequireShopAsync(shopIdentityId, apiKeyId, cancellationToken);
            if (shop.Error != null)
            {
                return shop.Error;
            }

            var part = await _db.BidLotParts.Include(row => row.BidLot).Include(row => row.Bids)
                .FirstOrDefaultAsync(row => row.PublicId == partId && !row.IsRemoved, cancellationToken);
            var bid = part?.Bids.FirstOrDefault(row => row.PublicId == bidId && !row.IsRemoved);
            if (part?.BidLot == null || bid == null)
            {
                return new BidLotCommandResult { StatusCode = 404 };
            }

            if (bid.WorkshopId != shop.WorkshopId)
            {
                return new BidLotCommandResult { StatusCode = 403, Message = "Only the shop that placed this bid can change it." };
            }

            if (amount.HasValue)
            {
                ApplyShopPrice(bid, amount);
            }

            if (leadTimeDays.HasValue)
            {
                bid.LeadDays = leadTimeDays;
            }

            if (shippingSet)
            {
                bid.EstimatedShipping = estimatedShipping;
            }

            if (notes != null)
            {
                var held = _moderation != null && await _moderation.HoldAsync("bid", bid.PublicId.ToString("D"), shopIdentityId, apiKeyId, notes, cancellationToken);
                bid.Notes = held ? null : notes;
            }

            bid.LastModified = DateTime.UtcNow;
            part.LastModified = bid.LastModified;
            part.BidLot.LastModified = bid.LastModified;
            await _db.SaveChangesAsync(cancellationToken);
            return new BidLotCommandResult { StatusCode = 200, Shop = BidLotMapper.ToShop(part.BidLot, part, shop.WorkshopId) };
        }

        public async Task<BidLotCommandResult> WithdrawBidAsync(int shopIdentityId, Guid? apiKeyId, Guid partId, Guid bidId, CancellationToken cancellationToken)
        {
            var shop = await RequireShopAsync(shopIdentityId, apiKeyId, cancellationToken);
            if (shop.Error != null)
            {
                return shop.Error;
            }

            var part = await _db.BidLotParts.Include(row => row.BidLot).Include(row => row.Bids)
                .FirstOrDefaultAsync(row => row.PublicId == partId && !row.IsRemoved, cancellationToken);
            var bid = part?.Bids.FirstOrDefault(row => row.PublicId == bidId && !row.IsRemoved);
            if (part?.BidLot == null || bid == null)
            {
                return new BidLotCommandResult { StatusCode = 404 };
            }

            if (bid.WorkshopId != shop.WorkshopId)
            {
                return new BidLotCommandResult { StatusCode = 403, Message = "Only the shop that placed this bid can change it." };
            }

            if (bid.Status == BidLotBidStatuses.Awarded)
            {
                return new BidLotCommandResult { StatusCode = 409, Message = "An awarded bid stays in place." };
            }

            bid.Status = BidLotBidStatuses.Withdrawn;
            bid.LastModified = DateTime.UtcNow;
            part.LastModified = bid.LastModified;
            await _db.SaveChangesAsync(cancellationToken);
            return new BidLotCommandResult { StatusCode = 200, Shop = BidLotMapper.ToShop(part.BidLot, part, shop.WorkshopId) };
        }

        private async Task<(int WorkshopId, BidLotCommandResult? Error)> RequireShopAsync(int identityId, Guid? apiKeyId, CancellationToken cancellationToken)
        {
            var blocked = await Blocked(identityId, apiKeyId, cancellationToken);
            if (blocked != null)
            {
                return (0, blocked);
            }

            var userId = await _db.Users.Where(user => EF.Property<int>(user, "IdentityId") == identityId).Select(user => (int?)user.Id).FirstOrDefaultAsync(cancellationToken);
            var workshopId = userId == null
                ? null
                : await _db.Set<Workshop>().Where(shop => shop.UserAccountId == userId && !shop.IsRemoved).Select(shop => (int?)shop.Id).FirstOrDefaultAsync(cancellationToken);
            if (workshopId == null)
            {
                return (0, new BidLotCommandResult
                {
                    StatusCode = 403,
                    Code = "shop_required",
                    Message = "A shop account is required to bid."
                });
            }

            return (workshopId.Value, null);
        }

        public async Task<BidLotCommandResult> DeclineBidAsync(int ownerIdentityId, Guid lotId, Guid partId, Guid bidId, string? reason, CancellationToken cancellationToken)
        {
            var lot = await LoadOwnedAsync(ownerIdentityId, lotId, cancellationToken);
            var part = lot?.Parts.FirstOrDefault(row => row.PublicId == partId && !row.IsRemoved);
            var bid = part?.Bids.FirstOrDefault(row => row.PublicId == bidId && !row.IsRemoved);
            if (lot == null || part == null || bid == null || lot.OwnerIdentityId != ownerIdentityId)
            {
                return new BidLotCommandResult { StatusCode = 404 };
            }

            if (bid.Status == BidLotBidStatuses.Declined)
            {
                return new BidLotCommandResult { StatusCode = 200, Lot = BidLotMapper.ToBuyer(lot) };
            }

            if (bid.Status != BidLotBidStatuses.Received)
            {
                return new BidLotCommandResult { StatusCode = 400, Message = "Only a received bid can be declined." };
            }

            var cleaned = CleanReason(reason);
            if (cleaned.Error != null)
            {
                return new BidLotCommandResult { StatusCode = 400, Message = cleaned.Error };
            }

            ApplyDecline(bid, cleaned.Value);
            part.LastModified = bid.LastModified;
            lot.LastModified = bid.LastModified;
            await _db.SaveChangesAsync(cancellationToken);
            await NotifyDeclineAsync(lot, part, bid, cancellationToken);
            return new BidLotCommandResult { StatusCode = 200, Lot = BidLotMapper.ToBuyer(lot) };
        }

        public async Task<BidLotCommandResult> DeclineLotAsync(int ownerIdentityId, Guid lotId, string? reason, CancellationToken cancellationToken)
        {
            var lot = await LoadOwnedAsync(ownerIdentityId, lotId, cancellationToken);
            if (lot == null || lot.OwnerIdentityId != ownerIdentityId)
            {
                return new BidLotCommandResult { StatusCode = 404 };
            }

            var cleaned = CleanReason(reason);
            if (cleaned.Error != null)
            {
                return new BidLotCommandResult { StatusCode = 400, Message = cleaned.Error };
            }

            var fresh = lot.Parts.Where(part => !part.IsRemoved).SelectMany(part => part.Bids.Where(bid => !bid.IsRemoved && bid.Status == BidLotBidStatuses.Received)).ToList();
            foreach (var bid in fresh)
            {
                ApplyDecline(bid, cleaned.Value);
            }

            if (fresh.Count > 0)
            {
                lot.LastModified = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
                foreach (var bid in fresh)
                {
                    var part = lot.Parts.First(row => row.Id == bid.BidLotPartId || row.Bids.Contains(bid));
                    await NotifyDeclineAsync(lot, part, bid, cancellationToken);
                }
            }

            return new BidLotCommandResult { StatusCode = 200, Lot = BidLotMapper.ToBuyer(lot) };
        }

        private void ApplyShopPrice(BidLotReceivedBid bid, decimal? shopAmount)
        {
            if (!shopAmount.HasValue)
            {
                return;
            }

            var percent = BuyerPriceMath.NormalizePercent(_pricing.Percent);
            bid.UnitCost = shopAmount;
            bid.MarkupPercent = percent;
            bid.Amount = BuyerPriceMath.Apply(shopAmount.Value, percent);
        }

        private static void ApplyDecline(BidLotReceivedBid bid, string? reason)
        {
            bid.Status = BidLotBidStatuses.Declined;
            bid.DeclineReason = reason;
            bid.DeclinedAt = DateTime.UtcNow;
            bid.LastModified = bid.DeclinedAt.Value;
        }

        private static (string? Value, string? Error) CleanReason(string? reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                return (null, null);
            }

            var trimmed = reason.Trim();
            return trimmed.Length > 2000 ? (null, "Reason is longer than 2000 characters.") : (trimmed, null);
        }

        private async Task NotifyDeclineAsync(BidLot lot, BidLotPart part, BidLotReceivedBid bid, CancellationToken cancellationToken)
        {
            if (_notifier == null)
            {
                return;
            }

            await _notifier.PublishAsync(lot.OwnerIdentityId, "bid.declined", new
            {
                lotId = lot.PublicId,
                partId = part.PublicId,
                bidId = bid.PublicId,
                amount = bid.Amount,
                currency = bid.Currency,
                leadTimeDays = bid.LeadDays,
                estimatedShipping = bid.EstimatedShipping,
                reason = bid.DeclineReason
            }, cancellationToken);
            if (bid.WorkshopId == null)
            {
                return;
            }

            var workshop = await _db.Set<Workshop>().Include(row => row.UserAccount).ThenInclude(row => row.Identity)
                .FirstOrDefaultAsync(row => row.Id == bid.WorkshopId, cancellationToken);
            var identityId = workshop?.UserAccount?.Identity?.Id;
            if (identityId == null || identityId == lot.OwnerIdentityId)
            {
                return;
            }

            await _notifier.PublishAsync(identityId.Value, "bid.declined", new
            {
                lotId = lot.PublicId,
                partId = part.PublicId,
                bidId = bid.PublicId,
                amount = bid.UnitCost,
                currency = bid.Currency,
                leadTimeDays = bid.LeadDays,
                estimatedShipping = bid.EstimatedShipping,
                reason = bid.DeclineReason
            }, cancellationToken);
        }

        private async Task<BidLotCommandResult?> Blocked(int identityId, Guid? apiKeyId, CancellationToken cancellationToken)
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

            return new BidLotCommandResult { StatusCode = 403, Code = code, Message = OffPlatformContactPolicy.BannedMessage };
        }

        private async Task ScreenLotAsync(BidLot lot, BidLotSubmitRequest request, CancellationToken cancellationToken)
        {
            if (_moderation == null)
            {
                return;
            }

            var lotText = string.Join('\n', new[] { lot.Name, lot.Notes }.Where(value => !string.IsNullOrWhiteSpace(value)));
            if (await _moderation.HoldAsync("lot", lot.PublicId.ToString("D"), request.OwnerIdentityId, request.ApiKeyId, lotText, cancellationToken))
            {
                lot.ReviewStatus = OffPlatformContactPolicy.UnderReview;
            }

            foreach (var part in lot.Parts)
            {
                var text = string.Join('\n', new[]
                {
                    part.PartName, part.Description, part.Requirements, part.Notes, part.ProcessDetail, part.FinishText
                }.Where(value => !string.IsNullOrWhiteSpace(value)));
                if (await _moderation.HoldAsync("part", part.PublicId.ToString("D"), request.OwnerIdentityId, request.ApiKeyId, text, cancellationToken))
                {
                    part.ReviewStatus = OffPlatformContactPolicy.UnderReview;
                }
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task<BidLot> PersistLotAsync(BidLotSubmitRequest request, BidLotManifestDocument document, BidLotAssembler.Result assembly, CancellationToken cancellationToken)
        {
            var lot = new BidLot
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = request.OwnerIdentityId,
                ReferenceNumber = await NextReferenceAsync(_db, cancellationToken),
                ClientReference = document.ClientReference,
                Name = document.Name ?? "Bid lot",
                Status = string.IsNullOrWhiteSpace(request.LotStatus) ? BidLotStatuses.Open : request.LotStatus,
                Notes = document.Notes,
                Kind = document.Kind,
                Process = document.Process,
                Folder = document.Folder,
                City = document.ShipTo?.City,
                State = document.ShipTo?.State,
                PostalCode = document.ShipTo?.PostalCode,
                Country = document.ShipTo?.Country,
                ManifestHash = assembly.RequestHash,
                PublishedAt = null,
                BidDeadlineUtc = document.BidDeadline
            };
            var order = 1;
            foreach (var partDocument in document.Parts)
            {
                var part = new BidLotPart
                {
                    PublicId = Guid.NewGuid(),
                    ClientReference = partDocument.ClientReference,
                    PartNumber = partDocument.PartNumber ?? "",
                    PartName = partDocument.PartName,
                    Description = partDocument.Description,
                    Quantity = partDocument.Quantity ?? 1,
                    Material = partDocument.Material,
                    Process = partDocument.Process,
                    ProcessDetail = partDocument.ProcessDetail,
                    ThicknessMm = partDocument.ThicknessMm,
                    SizeMm = partDocument.SizeMm,
                    Hands = partDocument.Hands,
                    FinishCode = partDocument.FinishCode,
                    FinishText = partDocument.FinishText,
                    FinishLotId = partDocument.FinishLotId,
                    QtyPerCart = partDocument.QtyPerCart,
                    Requirements = partDocument.Requirements,
                    Notes = partDocument.Notes,
                    Status = string.IsNullOrWhiteSpace(request.LotStatus) ? BidLotStatuses.Open : request.LotStatus,
                    City = partDocument.ShipTo?.City,
                    State = partDocument.ShipTo?.State,
                    PostalCode = partDocument.ShipTo?.PostalCode,
                    Country = partDocument.ShipTo?.Country,
                    SortOrder = order++,
                    BidDeadlineUtc = partDocument.BidDeadline
                };
                var match = assembly.PartMatches.FirstOrDefault(item => ReferenceEquals(item.Part, partDocument));
                if (match != null)
                {
                    foreach (var file in match.Files)
                    {
                        part.Files.Add(await StoreFileAsync(request, file, cancellationToken));
                    }
                }

                lot.Parts.Add(part);
            }

            var lotKey = string.IsNullOrWhiteSpace(document.ClientReference) ? (document.Name ?? "") : document.ClientReference;
            var references = assembly.ReferenceMatches.FirstOrDefault(item =>
                string.Equals(item.LotKey, lotKey, StringComparison.OrdinalIgnoreCase));
            if (references != null)
            {
                foreach (var file in references.Files)
                {
                    if (lot.ReferenceFiles.All(existing => !string.Equals(existing.FileName, file.RelativePath, StringComparison.OrdinalIgnoreCase)))
                    {
                        lot.ReferenceFiles.Add(await StoreFileAsync(request, file, cancellationToken));
                    }
                }
            }

            _db.BidLots.Add(lot);
            return lot;
        }

        private async Task<BidLotFile> StoreFileAsync(BidLotSubmitRequest request, BidLotIncomingFile file, CancellationToken cancellationToken)
        {
            var source = request.Files.First(item =>
                string.Equals(item.RelativePath, file.RelativePath, StringComparison.OrdinalIgnoreCase));
            if (source.Open == null)
            {
                throw new InvalidOperationException("A matched file has no content stream.");
            }

            await using var stream = source.Open();
            var stored = await _files.SaveAsync(file.FileName, stream, cancellationToken);
            return new BidLotFile
            {
                PublicId = Guid.NewGuid(),
                FileName = file.RelativePath,
                StoredFileName = stored.StoredFileName,
                ContentType = stored.ContentType,
                ByteSize = stored.ByteSize
            };
        }

        private IQueryable<BidLot> Owned(int ownerIdentityId)
        {
            return _db.BidLots.Where(lot => lot.OwnerIdentityId == ownerIdentityId && !lot.IsRemoved);
        }

        private static IQueryable<BidLot> WithChildren(IQueryable<BidLot> query)
        {
            return query
                .Include(lot => lot.Parts).ThenInclude(part => part.Files)
                .Include(lot => lot.Parts).ThenInclude(part => part.Bids)
                .Include(lot => lot.ReferenceFiles);
        }

        private async Task<BidLot?> LoadOwnedAsync(int ownerIdentityId, Guid publicId, CancellationToken cancellationToken)
        {
            return await WithChildren(Owned(ownerIdentityId))
                .FirstOrDefaultAsync(lot => lot.PublicId == publicId, cancellationToken);
        }

        private async Task<List<BidLot>> LoadOwnedAsync(int ownerIdentityId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        {
            return await WithChildren(Owned(ownerIdentityId))
                .Where(lot => ids.Contains(lot.PublicId))
                .ToListAsync(cancellationToken);
        }

        internal static async Task<string> NextReferenceAsync(VectarrPostgresDBContext db, CancellationToken cancellationToken)
        {
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var chars = new char[5];
                for (var i = 0; i < chars.Length; i++)
                {
                    chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
                }

                var candidate = "BL-" + DateTime.UtcNow.ToString("yyMMdd") + "-" + new string(chars);
                if (!await db.BidLots.AnyAsync(lot => lot.ReferenceNumber == candidate, cancellationToken)
                    && db.BidLots.Local.All(lot => lot.ReferenceNumber != candidate))
                {
                    return candidate;
                }
            }

            throw new InvalidOperationException("Could not generate a bid lot reference number.");
        }

        private static BidLotCommandResult Replay(List<BidLot> lots, BidLotBulkResult bulk)
        {
            bulk.Valid = true;
            bulk.Replayed = true;
            bulk.Created = false;
            bulk.Lots = lots.Select(BidLotMapper.ToBuyer).ToList();
            bulk.Lot = bulk.Lots.Count == 1 ? bulk.Lots[0] : null;
            return new BidLotCommandResult { StatusCode = 200, Bulk = bulk };
        }

        public async Task<IReadOnlyList<Guid>> CreateDraftLotsAsync(BidLotSubmitRequest request, BidLotAssembler.Result assembly, CancellationToken cancellationToken)
        {
            var created = new List<BidLot>();
            foreach (var document in assembly.Lots)
            {
                created.Add(await PersistLotAsync(request, document, assembly, cancellationToken));
            }

            await _db.SaveChangesAsync(cancellationToken);
            if (_moderation != null)
            {
                foreach (var lot in created)
                {
                    await ScreenLotAsync(lot, request, cancellationToken);
                }
            }

            return created.Select(lot => lot.PublicId).ToList();
        }

        private static BidLotBulkResult Report(BidLotAssembler.Result assembly, bool dryRun)
        {
            var partFiles = assembly.PartMatches.Sum(part => part.Files.Count);
            var referenceFiles = assembly.ReferenceMatches.Sum(match => match.Files.Count);
            return new BidLotBulkResult
            {
                Valid = !assembly.HasErrors,
                DryRun = dryRun,
                RequestHash = assembly.RequestHash,
                Summary = new BidLotBulkSummary
                {
                    LotCount = assembly.Lots.Count,
                    PartCount = assembly.Lots.Sum(lot => lot.Parts.Count),
                    PieceCount = assembly.Lots.Sum(lot => lot.Parts.Sum(part => part.Quantity ?? 0)),
                    MatchedFileCount = partFiles,
                    PartFileCount = partFiles,
                    ReferenceFileCount = referenceFiles,
                    ErrorCount = assembly.Issues.Count(issue => issue.Severity == BidLotIssueSeverity.Error),
                    WarningCount = assembly.Issues.Count(issue => issue.Severity == BidLotIssueSeverity.Warning)
                },
                Issues = assembly.Issues
            };
        }

        private static List<Guid> ParseIds(string text)
        {
            return text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(value => Guid.TryParse(value, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToList();
        }

        private static DateTime SpecifyUtc(DateTime value)
        {
            return value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
        }
    }

    public static class BidLotMapper
    {
        public static DateTime UpdatedAt(BidLot lot)
        {
            var times = new List<DateTime> { lot.LastModified };
            foreach (var part in lot.Parts.Where(part => !part.IsRemoved))
            {
                times.Add(part.LastModified);
                times.AddRange(part.Files.Where(file => !file.IsRemoved).Select(file => file.LastModified));
                times.AddRange(part.Bids.Where(bid => !bid.IsRemoved).Select(bid => bid.LastModified));
            }

            times.AddRange(lot.ReferenceFiles.Where(file => !file.IsRemoved).Select(file => file.LastModified));
            return times.Max();
        }

        public static BidLotBuyerModel ToBuyer(BidLot lot)
        {
            var parts = lot.Parts.Where(part => !part.IsRemoved).OrderBy(part => part.SortOrder).Select(part => ToPart(lot, part)).ToList();
            var bidCount = parts.Sum(part => part.Bids.Count);
            return new BidLotBuyerModel
            {
                Id = lot.PublicId,
                ReferenceNumber = lot.ReferenceNumber,
                ClientReference = lot.ClientReference,
                Name = lot.Name,
                Status = BidLotStatuses.Effective(lot.Status, bidCount),
                ReviewStatus = lot.ReviewStatus,
                Notes = lot.Notes,
                Kind = lot.Kind,
                Process = lot.Process,
                Folder = lot.Folder,
                PublishedAt = lot.PublishedAt.HasValue ? DateTime.SpecifyKind(lot.PublishedAt.Value, DateTimeKind.Utc) : null,
                BidDeadline = lot.BidDeadlineUtc.HasValue ? DateTime.SpecifyKind(lot.BidDeadlineUtc.Value, DateTimeKind.Utc) : null,
                ShipTo = Ship(lot.City, lot.State, lot.PostalCode, lot.Country),
                ReferenceFiles = lot.ReferenceFiles.Where(file => !file.IsRemoved).Select(ToFile).ToList(),
                CreatedAt = DateTime.SpecifyKind(lot.CreatedDate, DateTimeKind.Utc),
                UpdatedAt = DateTime.SpecifyKind(UpdatedAt(lot), DateTimeKind.Utc),
                Parts = parts
            };
        }

        public static BidLotSummaryModel ToSummary(BidLot lot)
        {
            var parts = lot.Parts.Where(part => !part.IsRemoved).ToList();
            var bids = parts.SelectMany(part => part.Bids.Where(bid => !bid.IsRemoved)).Count();
            return new BidLotSummaryModel
            {
                Id = lot.PublicId,
                ReferenceNumber = lot.ReferenceNumber,
                ClientReference = lot.ClientReference,
                Name = lot.Name,
                Status = BidLotStatuses.Effective(lot.Status, bids),
                PartCount = parts.Count,
                BidCount = bids,
                CreatedAt = DateTime.SpecifyKind(lot.CreatedDate, DateTimeKind.Utc),
                UpdatedAt = DateTime.SpecifyKind(UpdatedAt(lot), DateTimeKind.Utc)
            };
        }

        public static ShopBidView ToShop(BidLot lot, BidLotPart part, int workshopId)
        {
            var card = ToPublic(lot, part);
            return new ShopBidView
            {
                PartId = card.Id,
                Name = card.Name,
                PartNumber = card.PartNumber,
                Process = card.Process,
                ProcessKind = card.ProcessKind,
                Material = card.Material,
                Quantity = card.Quantity,
                City = card.City,
                State = card.State,
                Country = card.Country,
                Status = card.Status,
                Bids = part.Bids.Where(bid => !bid.IsRemoved && bid.WorkshopId == workshopId)
                    .OrderBy(bid => bid.ReceivedAt)
                    .Select(bid => new ShopOwnBid
                    {
                        Id = bid.PublicId,
                        Status = bid.Status,
                        Amount = bid.UnitCost ?? bid.Amount,
                        Currency = bid.Currency,
                        LeadTimeDays = bid.LeadDays,
                        EstimatedShipping = bid.EstimatedShipping,
                        Notes = bid.Notes,
                        ReceivedAt = DateTime.SpecifyKind(bid.ReceivedAt, DateTimeKind.Utc)
                    }).ToList()
            };
        }

        public static PublicBidLotCard ToPublic(BidLot lot, BidLotPart part)
        {
            var shipCity = part.City ?? lot.City;
            var shipState = part.State ?? lot.State;
            var shipCountry = part.Country ?? lot.Country;
            var process = string.IsNullOrWhiteSpace(part.Process) ? lot.Process ?? "" : part.Process;
            var name = part.PartName ?? part.Description ?? lot.Name;
            return new PublicBidLotCard
            {
                Id = part.PublicId.ToString("D"),
                Name = name,
                PartNumber = part.PartNumber,
                Process = process,
                ProcessKind = BidLotProcessKind.From(process, part.ProcessDetail),
                Material = part.Material ?? "",
                Quantity = part.Quantity,
                City = shipCity ?? "",
                State = shipState ?? "",
                Country = shipCountry ?? "",
                Status = PublicStatus(lot, part)
            };
        }

        private static BidLotPartBuyerModel ToPart(BidLot lot, BidLotPart part)
        {
            var bids = part.Bids.Where(bid => !bid.IsRemoved).OrderBy(bid => bid.ReceivedAt).Select(bid => new BidLotBidBuyerModel
            {
                Id = bid.PublicId,
                Status = bid.Status,
                Amount = bid.Amount,
                Currency = bid.Currency,
                LeadDays = bid.LeadDays,
                LeadTimeDays = bid.LeadDays,
                EstimatedShipping = bid.EstimatedShipping,
                Notes = bid.Notes,
                DeclineReason = bid.DeclineReason,
                ReceivedAt = DateTime.SpecifyKind(bid.ReceivedAt, DateTimeKind.Utc)
            }).ToList();
            var partShip = Ship(part.City, part.State, part.PostalCode, part.Country);
            return new BidLotPartBuyerModel
            {
                Id = part.PublicId,
                ClientReference = part.ClientReference,
                PartNumber = part.PartNumber,
                PartName = part.PartName,
                Description = part.Description,
                Quantity = part.Quantity,
                Material = part.Material,
                Process = part.Process,
                ProcessDetail = part.ProcessDetail,
                ThicknessMm = part.ThicknessMm,
                SizeMm = part.SizeMm,
                Hands = part.Hands,
                FinishCode = part.FinishCode,
                FinishText = part.FinishText,
                FinishLotId = part.FinishLotId,
                QtyPerCart = part.QtyPerCart,
                Requirements = part.Requirements,
                Notes = part.Notes,
                Status = BidLotStatuses.Effective(part.Status, bids.Count),
                ReviewStatus = part.ReviewStatus,
                ShipToSource = partShip == null ? "lot" : "part",
                ShipTo = partShip ?? Ship(lot.City, lot.State, lot.PostalCode, lot.Country),
                SortOrder = part.SortOrder,
                BidDeadline = part.BidDeadlineUtc.HasValue ? DateTime.SpecifyKind(part.BidDeadlineUtc.Value, DateTimeKind.Utc) : null,
                UpdatedAt = DateTime.SpecifyKind(part.LastModified, DateTimeKind.Utc),
                Files = part.Files.Where(file => !file.IsRemoved).Select(ToFile).ToList(),
                Bids = bids
            };
        }

        private static BidLotFileBuyerModel ToFile(BidLotFile file)
        {
            return new BidLotFileBuyerModel
            {
                Id = file.PublicId,
                FileName = file.FileName,
                ContentType = file.ContentType,
                ByteSize = file.ByteSize
            };
        }

        private static BidLotShipTo? Ship(string? city, string? state, string? postal, string? country)
        {
            var ship = new BidLotShipTo { City = city, State = state, PostalCode = postal, Country = country };
            return ship.IsEmpty ? null : ship;
        }

        private static string PublicStatus(BidLot lot, BidLotPart part)
        {
            if (lot.Status is BidLotStatuses.Cancelled or BidLotStatuses.Closed)
            {
                return lot.Status;
            }

            if (part.Status is BidLotStatuses.Cancelled or BidLotStatuses.Closed or BidLotStatuses.Awarded)
            {
                return part.Status;
            }

            return BidLotStatuses.Open;
        }
    }
}
