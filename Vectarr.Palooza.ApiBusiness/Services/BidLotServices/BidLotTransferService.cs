using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BidLotServices
{
    public sealed class BidLotTransferResult
    {
        public int StatusCode { get; init; }
        public string? Message { get; init; }
        public BidLotTransferResponse? Body { get; init; }
    }

    /// <summary>
    /// Vectarr admins upload parts for a client on their own account, then move them to the client's account.
    /// Moving parts changes who owns them. It never publishes or unpublishes them.
    /// </summary>
    public sealed class BidLotTransferService
    {
        public const int MinSearchLength = 2;
        private const int MaxAccounts = 20;

        private readonly VectarrPostgresDBContext _db;
        private readonly ILogger<BidLotTransferService> _logger;

        public BidLotTransferService(VectarrPostgresDBContext db, ILogger<BidLotTransferService> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>Accounts whose name, email, or company contains the text.</summary>
        public async Task<BidLotAccountListResponse> SearchAccountsAsync(string? search, CancellationToken cancellationToken)
        {
            var term = (search ?? "").Trim().ToLower();
            if (term.Length < MinSearchLength)
            {
                return new BidLotAccountListResponse();
            }

            var users = LiveUsers().Where(user =>
                user.Email!.ToLower().Contains(term)
                || ((user.Identity.FirstName ?? "") + " " + (user.Identity.LastName ?? "")).ToLower().Contains(term)
                || (user.Workshop != null && user.Workshop.Name != null && user.Workshop.Name.ToLower().Contains(term))
                || (user.Creator != null && user.Creator.Company != null && user.Creator.Company.ToLower().Contains(term)));
            return new BidLotAccountListResponse
            {
                Accounts = await ToAccounts(users.OrderBy(user => user.Email).Take(MaxAccounts)).ToListAsync(cancellationToken)
            };
        }

        /// <summary>Null when the account does not exist.</summary>
        public async Task<AdminBidLotListResponse?> ListAsync(int accountId, CancellationToken cancellationToken)
        {
            var account = await AccountAsync(accountId, cancellationToken);
            if (account == null)
            {
                return null;
            }

            var lots = await _db.BidLots.AsNoTracking()
                .Where(lot => lot.OwnerIdentityId == accountId && !lot.IsRemoved)
                .Select(lot => new
                {
                    lot.Id,
                    Model = new AdminBidLotModel
                    {
                        Id = lot.PublicId,
                        ReferenceNumber = lot.ReferenceNumber,
                        ClientReference = lot.ClientReference,
                        Name = lot.Name,
                        Status = lot.Status,
                        PublishedAt = lot.PublishedAt,
                        CreatedAt = lot.CreatedDate,
                        ReferenceFileCount = lot.ReferenceFiles.Count(file => !file.IsRemoved),
                        Parts = lot.Parts.Where(part => !part.IsRemoved).OrderBy(part => part.SortOrder).Select(part => new AdminBidLotPartModel
                        {
                            Id = part.PublicId,
                            PartNumber = part.PartNumber,
                            PartName = part.PartName,
                            Quantity = part.Quantity,
                            Material = part.Material,
                            Process = part.Process,
                            Status = part.Status,
                            FileCount = part.Files.Count(file => !file.IsRemoved),
                            BidCount = part.Bids.Count(bid => !bid.IsRemoved),
                            Awarded = part.Status == BidLotStatuses.Awarded
                                || part.Bids.Any(bid => !bid.IsRemoved && bid.Status == BidLotBidStatuses.Awarded)
                        }).ToList()
                    }
                })
                .ToListAsync(cancellationToken);
            var inProject = await InProjectAsync(lots.Select(lot => lot.Id).ToList(), cancellationToken);
            foreach (var lot in lots)
            {
                lot.Model.BlockedReason = BlockedReason(lot.Model.Status, inProject.Contains(lot.Id));
                lot.Model.CreatedAt = DateTime.SpecifyKind(lot.Model.CreatedAt, DateTimeKind.Utc);
                if (lot.Model.PublishedAt.HasValue)
                {
                    lot.Model.PublishedAt = DateTime.SpecifyKind(lot.Model.PublishedAt.Value, DateTimeKind.Utc);
                }
            }

            return new AdminBidLotListResponse
            {
                Account = account,
                Lots = lots.Select(lot => lot.Model)
                    .OrderByDescending(lot => lot.CreatedAt.Date)
                    .ThenBy(lot => lot.ClientReference ?? lot.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList()
            };
        }

        /// <summary>
        /// Moves the parts in one save: either all of them move or none do. A lot moves whole when all of its parts
        /// are selected. Otherwise the selected parts go to a copy of the lot on the new account, and the rest stay.
        /// </summary>
        public async Task<BidLotTransferResult> TransferAsync(int adminIdentityId, BidLotTransferRequest? request, CancellationToken cancellationToken)
        {
            var partIds = (request?.PartIds ?? []).Where(id => id != Guid.Empty).ToHashSet();
            if (request == null || partIds.Count == 0)
            {
                return Refuse(400, "Select at least one part.");
            }

            if (request.FromAccountId == request.ToAccountId)
            {
                return Refuse(400, "Those parts are already on that account.");
            }

            var account = await AccountAsync(request.ToAccountId, cancellationToken);
            if (account == null)
            {
                return Refuse(404, "That account was not found.");
            }

            if (await _db.AccountBans.AnyAsync(ban => ban.IdentityId == account.Id && ban.LiftedAt == null, cancellationToken))
            {
                return Refuse(409, "That account is banned, so parts cannot be moved to it.");
            }

            var lots = await _db.BidLots
                .Include(lot => lot.Parts).ThenInclude(part => part.Bids)
                .Include(lot => lot.ReferenceFiles)
                .Where(lot => lot.OwnerIdentityId == request.FromAccountId && !lot.IsRemoved
                    && lot.Parts.Any(part => !part.IsRemoved && partIds.Contains(part.PublicId)))
                .ToListAsync(cancellationToken);
            if (lots.Sum(lot => Live(lot).Count(part => partIds.Contains(part.PublicId))) != partIds.Count)
            {
                return Refuse(409, "Some of those parts are no longer on that account. Reload the list and try again.");
            }

            var inProject = await InProjectAsync(lots.Select(lot => lot.Id).ToList(), cancellationToken);
            var references = lots.Where(lot => lot.ClientReference != null).Select(lot => lot.ClientReference!).ToList();
            var existing = await _db.BidLots.Include(lot => lot.Parts)
                .Where(lot => lot.OwnerIdentityId == account.Id && !lot.IsRemoved
                    && lot.ClientReference != null && references.Contains(lot.ClientReference))
                .ToListAsync(cancellationToken);
            var existingInProject = await InProjectAsync(existing.Select(lot => lot.Id).ToList(), cancellationToken);

            var moves = new List<Move>();
            foreach (var lot in lots)
            {
                var label = lot.ClientReference ?? lot.Name;
                var blocked = BlockedReason(lot.Status, inProject.Contains(lot.Id));
                if (blocked != null)
                {
                    return Refuse(409, "Nothing was moved. " + label + ": " + blocked);
                }

                var selected = Live(lot).Where(part => partIds.Contains(part.PublicId)).ToList();
                var awarded = selected.FirstOrDefault(IsAwarded);
                if (awarded != null)
                {
                    return Refuse(409, "Nothing was moved. " + label + ": part " + awarded.PartNumber + " is already awarded.");
                }

                var whole = selected.Count == Live(lot).Count();
                var target = existing.FirstOrDefault(row => string.Equals(row.ClientReference, lot.ClientReference, StringComparison.Ordinal));
                if (target != null)
                {
                    var conflict = JoinConflict(lot, target, selected, existingInProject.Contains(target.Id));
                    if (conflict != null)
                    {
                        return Refuse(409, "Nothing was moved. " + label + ": " + conflict);
                    }
                }

                // A hold on the lot's text is cleared by lot id, so a copy of a held lot could never be cleared.
                if ((target != null || !whole) && lot.ReviewStatus != OffPlatformContactPolicy.Published)
                {
                    return Refuse(409, "Nothing was moved. " + label + ": this lot is held for review. Clear it in the review queue, or move the whole lot.");
                }

                moves.Add(new Move(lot, target, selected, whole));
            }

            var now = DateTime.UtcNow;
            foreach (var move in moves)
            {
                move.Lot.LastModified = now;
                if (move.Target == null && move.Whole)
                {
                    move.Lot.OwnerIdentityId = account.Id;
                    continue;
                }

                var target = move.Target;
                if (target == null)
                {
                    target = await CopyAsync(move.Lot, account.Id, cancellationToken);
                    _db.BidLots.Add(target);
                }

                target.LastModified = now;
                foreach (var part in move.Parts)
                {
                    part.BidLot = target;
                    part.LastModified = now;
                }

                // Its last parts joined the lot that was already there.
                if (move.Whole)
                {
                    move.Lot.IsRemoved = true;
                }
            }

            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "Admin identity {AdminId} moved {Parts} parts in {Lots} lots from identity {FromId} to identity {ToId}.",
                adminIdentityId, partIds.Count, moves.Count, request.FromAccountId, account.Id);
            return new BidLotTransferResult
            {
                StatusCode = 200,
                Body = new BidLotTransferResponse { Account = account, PartCount = partIds.Count, LotCount = moves.Count }
            };
        }

        private sealed record Move(BidLot Lot, BidLot? Target, List<BidLotPart> Parts, bool Whole);

        private static string? BlockedReason(string status, bool inProject)
        {
            if (status != BidLotStatuses.Open)
            {
                return "only an open lot can be moved. This one is " + status + ".";
            }

            return inProject ? "this lot is in a project. Take it out of the project first." : null;
        }

        /// <summary>
        /// A lot reference is unique on an account. Parts may join the lot already there only when it holds
        /// other parts of the same upload.
        /// </summary>
        private static string? JoinConflict(BidLot lot, BidLot target, List<BidLotPart> selected, bool targetInProject)
        {
            if (string.IsNullOrEmpty(lot.ManifestHash) || !string.Equals(lot.ManifestHash, target.ManifestHash, StringComparison.Ordinal))
            {
                return "that account already has a different lot with this reference.";
            }

            if (Live(target).Any(there => selected.Any(part => SamePart(part, there))))
            {
                return "that account already has these parts.";
            }

            if (target.Status != BidLotStatuses.Open || targetInProject || target.ReviewStatus != OffPlatformContactPolicy.Published)
            {
                return "that account already has this lot, and it cannot take more parts now.";
            }

            // Joining would publish or hide the parts without anyone choosing to.
            return (lot.PublishedAt != null) == (target.PublishedAt != null)
                ? null
                : "one half of this lot is published and the other is not. Publish or unpublish one so they match.";
        }

        private static bool SamePart(BidLotPart left, BidLotPart right)
        {
            return left.ClientReference != null || right.ClientReference != null
                ? string.Equals(left.ClientReference, right.ClientReference, StringComparison.Ordinal)
                : string.Equals(left.PartNumber, right.PartNumber, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>A lot with no parts. The reference files are listed on both lots and stored once.</summary>
        private async Task<BidLot> CopyAsync(BidLot lot, int ownerIdentityId, CancellationToken cancellationToken)
        {
            return new BidLot
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = ownerIdentityId,
                ReferenceNumber = await BidLotService.NextReferenceAsync(_db, cancellationToken),
                ClientReference = lot.ClientReference,
                Name = lot.Name,
                Status = lot.Status,
                Notes = lot.Notes,
                Kind = lot.Kind,
                Process = lot.Process,
                Folder = lot.Folder,
                City = lot.City,
                State = lot.State,
                PostalCode = lot.PostalCode,
                Country = lot.Country,
                ManifestHash = lot.ManifestHash,
                PublishedAt = lot.PublishedAt,
                BidDeadlineUtc = lot.BidDeadlineUtc,
                DeadlineNotifiedAt = lot.DeadlineNotifiedAt,
                ReferenceFiles = lot.ReferenceFiles.Where(file => !file.IsRemoved).Select(file => new BidLotFile
                {
                    PublicId = Guid.NewGuid(),
                    FileName = file.FileName,
                    StoredFileName = file.StoredFileName,
                    ContentType = file.ContentType,
                    ByteSize = file.ByteSize
                }).ToList()
            };
        }

        private static IEnumerable<BidLotPart> Live(BidLot lot) => lot.Parts.Where(part => !part.IsRemoved);

        private static bool IsAwarded(BidLotPart part)
        {
            return part.Status == BidLotStatuses.Awarded
                || part.Bids.Any(bid => !bid.IsRemoved && bid.Status == BidLotBidStatuses.Awarded);
        }

        private async Task<HashSet<int>> InProjectAsync(List<int> lotIds, CancellationToken cancellationToken)
        {
            if (lotIds.Count == 0)
            {
                return [];
            }

            var rows = await _db.BuyerProjectLots
                .Where(row => lotIds.Contains(row.BidLotId) && !row.IsRemoved)
                .Select(row => row.BidLotId)
                .ToListAsync(cancellationToken);
            return rows.ToHashSet();
        }

        private async Task<BidLotAccountModel?> AccountAsync(int accountId, CancellationToken cancellationToken)
        {
            return await ToAccounts(LiveUsers().Where(user => user.Identity.Id == accountId)).FirstOrDefaultAsync(cancellationToken);
        }

        private IQueryable<UserAccount> LiveUsers()
        {
            return _db.Users.AsNoTracking().Where(user => !user.IsRemoved && user.Email != null && user.Identity != null && !user.Identity.IsRemoved);
        }

        private static IQueryable<BidLotAccountModel> ToAccounts(IQueryable<UserAccount> users)
        {
            return users.Select(user => new BidLotAccountModel
            {
                Id = user.Identity.Id,
                Name = ((user.Identity.FirstName ?? "") + " " + (user.Identity.LastName ?? "")).Trim(),
                Email = user.Email!,
                Company = user.Workshop != null ? user.Workshop.Name : user.Creator != null ? user.Creator.Company : null
            });
        }

        private static BidLotTransferResult Refuse(int statusCode, string message)
        {
            return new BidLotTransferResult { StatusCode = statusCode, Message = message };
        }
    }
}
