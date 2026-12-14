using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices
{
    public sealed class BuyerProjectResult
    {
        public int StatusCode { get; init; } = 200;
        public string? Message { get; init; }
        public BuyerProjectDetail? Project { get; init; }
        public BuyerProjectListResponse? List { get; init; }
        public BuyerProjectStatusDocument? Status { get; init; }
        public ProjectComparisonResult? Comparison { get; init; }
        public BuyerProjectBidModel? Bid { get; init; }
        public string? ETag { get; init; }
        public bool NotModified { get; init; }
    }

    /// <summary>
    /// Buyer projects group existing bid lots. Shop prices live here, not on instant-quote checkout.
    /// </summary>
    public sealed class BuyerProjectService
    {
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private readonly VectarrPostgresDBContext _db;
        private readonly IBidLotNotifier? _notifier;
        private readonly bool _ordersEnabled;
        private readonly BuyerMarkupOptions _pricing;
        private readonly BuyerProjectOrderService _orders;

        public BuyerProjectService(VectarrPostgresDBContext db, IBidLotNotifier? notifier = null, ProjectOrderOptions? orders = null, BuyerMarkupOptions? pricing = null, BuyerProjectOrderService? orderService = null)
        {
            _db = db;
            _notifier = notifier;
            _ordersEnabled = orders?.Enabled == true;
            _pricing = pricing ?? new BuyerMarkupOptions();
            _orders = orderService ?? new BuyerProjectOrderService(db, orders, notifier);
        }

        public BuyerProjectFeaturesModel Features()
        {
            return new BuyerProjectFeaturesModel { ProjectOrdersEnabled = _ordersEnabled };
        }

        public async Task<BuyerProjectResult> CreateAsync(int ownerIdentityId, BuyerProjectCreateRequest request, CancellationToken cancellationToken)
        {
            var name = Clean(request.Name, 200);
            if (name == null)
            {
                return Problem(400, "Name is required.");
            }

            if (!TryCurrency(request.Currency, out var currency, out var currencyError))
            {
                return Problem(400, currencyError!);
            }

            var notes = Clean(request.Notes, 4000);
            if (request.Notes != null && notes == null && request.Notes.Trim().Length > 4000)
            {
                return Problem(400, "Notes are longer than 4000 characters.");
            }

            var clientReference = Clean(request.ClientReference, 120);
            if (request.ClientReference != null && request.ClientReference.Trim().Length > 120)
            {
                return Problem(400, "clientReference is longer than 120 characters.");
            }

            if (clientReference != null && await _db.BuyerProjects.AnyAsync(
                    row => row.OwnerIdentityId == ownerIdentityId && row.ClientReference == clientReference && !row.IsRemoved, cancellationToken))
            {
                return Problem(409, "clientReference is already used on another project.");
            }

            var lots = await LoadOwnedLotsAsync(ownerIdentityId, request.LotIds, cancellationToken);
            if (lots == null)
            {
                return Problem(404, "One or more lots were not found.");
            }

            var attached = await AttachedLotIdsAsync(lots.Select(lot => lot.Id).ToList(), cancellationToken);
            if (attached.Count > 0)
            {
                return Problem(400, "A lot is already on a project.");
            }

            var project = new BuyerProject
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = ownerIdentityId,
                ReferenceNumber = await NextReferenceAsync("BP-", _db.BuyerProjects.Select(row => row.ReferenceNumber), cancellationToken),
                ClientReference = clientReference,
                Name = name,
                Notes = notes,
                Currency = currency,
                AllowSplitBidding = request.AllowSplitBidding,
                OfferWholePackage = request.OfferWholePackage,
                Status = ProjectCustomerStatus.Draft
            };
            var order = 0;
            foreach (var lot in lots)
            {
                project.Lots.Add(new BuyerProjectLot
                {
                    BidLot = lot,
                    SortOrder = order++,
                    SplitBidding = request.AllowSplitBidding
                });
            }

            if (request.OfferWholePackage)
            {
                project.Packages.Add(WholePackage());
            }

            _db.BuyerProjects.Add(project);
            await _db.SaveChangesAsync(cancellationToken);
            var graph = await LoadAsync(project.PublicId, cancellationToken);
            Record(graph!);
            await _db.SaveChangesAsync(cancellationToken);
            return new BuyerProjectResult { StatusCode = 201, Project = Map(graph!, Audience.Buyer, null), ETag = Etag(graph!) };
        }

        public async Task<BuyerProjectResult> UpdateAsync(int ownerIdentityId, Guid projectId, BuyerProjectUpdateRequest request, CancellationToken cancellationToken)
        {
            var graph = await LoadOwnedAsync(ownerIdentityId, projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            if (request.Name != null)
            {
                var name = Clean(request.Name, 200);
                if (name == null)
                {
                    return Problem(400, "Name is required.");
                }

                graph.Project.Name = name;
            }

            if (request.Notes != null)
            {
                if (request.Notes.Trim().Length > 4000)
                {
                    return Problem(400, "Notes are longer than 4000 characters.");
                }

                graph.Project.Notes = Clean(request.Notes, 4000);
            }

            if (request.AllowSplitBidding.HasValue)
            {
                graph.Project.AllowSplitBidding = request.AllowSplitBidding.Value;
            }

            if (request.OfferWholePackage.HasValue)
            {
                var error = await SetWholePackageAsync(graph, request.OfferWholePackage.Value, cancellationToken);
                if (error != null)
                {
                    return Problem(409, error);
                }
            }

            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            return Detail(graph, Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> AttachLotsAsync(int ownerIdentityId, Guid projectId, IReadOnlyList<Guid> lotIds, CancellationToken cancellationToken)
        {
            var graph = await LoadOwnedAsync(ownerIdentityId, projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            if (lotIds == null || lotIds.Count == 0)
            {
                return Problem(400, "lotIds is required.");
            }

            var lots = await LoadOwnedLotsAsync(ownerIdentityId, lotIds, cancellationToken);
            if (lots == null)
            {
                return Problem(404, "One or more lots were not found.");
            }

            var attached = await AttachedLotIdsAsync(lots.Select(lot => lot.Id).ToList(), cancellationToken);
            if (attached.Count > 0)
            {
                return Problem(400, "A lot is already on a project.");
            }

            var sort = graph.Memberships.Count == 0 ? 0 : graph.Memberships.Max(row => row.SortOrder) + 1;
            foreach (var lot in lots)
            {
                var membership = new BuyerProjectLot
                {
                    BidLot = lot,
                    SortOrder = sort++,
                    SplitBidding = graph.Project.AllowSplitBidding
                };
                graph.Project.Lots.Add(membership);
                graph.Memberships.Add(membership);
                var parts = await _db.BidLotParts.Where(part => part.BidLotId == lot.Id && !part.IsRemoved).ToListAsync(cancellationToken);
                graph.Parts.AddRange(parts);
            }

            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            graph = await LoadAsync(projectId, cancellationToken);
            return Detail(graph!, Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> MovePartsAsync(int ownerIdentityId, Guid projectId, BuyerProjectMoveRequest request, CancellationToken cancellationToken)
        {
            var graph = await LoadOwnedAsync(ownerIdentityId, projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            var partIds = (request.PartIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
            if (partIds.Count == 0)
            {
                return Problem(400, "partIds is required.");
            }

            var hasTarget = request.TargetLotId.HasValue && request.TargetLotId.Value != Guid.Empty;
            var hasNew = request.NewLot != null;
            if (hasTarget == hasNew)
            {
                return Problem(400, "Send either targetLotId or newLot.");
            }

            var parts = new List<BidLotPart>();
            foreach (var partId in partIds)
            {
                var part = graph.Parts.FirstOrDefault(row => row.PublicId == partId);
                if (part == null)
                {
                    return Problem(404, "One or more parts were not found.");
                }

                if (IsAwarded(graph, part))
                {
                    return Problem(400, "An awarded part cannot be moved.");
                }

                parts.Add(part);
            }

            BidLot target;
            if (hasTarget)
            {
                var membership = graph.Memberships.FirstOrDefault(row => row.BidLot?.PublicId == request.TargetLotId);
                if (membership?.BidLot == null)
                {
                    return Problem(400, "The target lot is not in this project.");
                }

                target = membership.BidLot;
            }
            else
            {
                var lotName = Clean(request.NewLot!.Name, 200);
                if (lotName == null)
                {
                    return Problem(400, "New lot name is required.");
                }

                var source = graph.Memberships.Select(row => row.BidLot).FirstOrDefault(lot => lot != null && lot.Id == parts[0].BidLotId);
                target = new BidLot
                {
                    PublicId = Guid.NewGuid(),
                    OwnerIdentityId = ownerIdentityId,
                    ReferenceNumber = await NextReferenceAsync("BL-", _db.BidLots.Select(row => row.ReferenceNumber), cancellationToken),
                    Name = lotName,
                    Status = BidLotStatuses.Open,
                    Process = Clean(request.NewLot.Process, 120),
                    City = source?.City,
                    State = source?.State,
                    PostalCode = source?.PostalCode,
                    Country = source?.Country,
                    PublishedAt = graph.Project.PublishedAt
                };
                var membership = new BuyerProjectLot
                {
                    BidLot = target,
                    SortOrder = graph.Memberships.Count == 0 ? 0 : graph.Memberships.Max(row => row.SortOrder) + 1,
                    SplitBidding = graph.Project.AllowSplitBidding && request.NewLot.SplitBidding
                };
                graph.Project.Lots.Add(membership);
                graph.Memberships.Add(membership);
                _db.BidLots.Add(target);
            }

            var existingNumbers = graph.Parts
                .Where(part => part.BidLotId == target.Id && !parts.Contains(part))
                .Select(part => part.PartNumber)
                .ToList();
            foreach (var part in parts)
            {
                if (existingNumbers.Any(number => string.Equals(number, part.PartNumber, StringComparison.OrdinalIgnoreCase)))
                {
                    return Problem(400, "partNumber must be unique in the lot.");
                }

                existingNumbers.Add(part.PartNumber);
            }

            var sort = graph.Parts.Where(part => part.BidLotId == target.Id).Select(part => part.SortOrder).DefaultIfEmpty(0).Max();
            var now = DateTime.UtcNow;
            foreach (var part in parts)
            {
                var sourceLot = graph.Memberships.Select(row => row.BidLot).FirstOrDefault(lot => lot != null && lot.Id == part.BidLotId);
                if (sourceLot != null)
                {
                    sourceLot.LastModified = now;
                }

                part.BidLot = target;
                if (target.Id != 0)
                {
                    part.BidLotId = target.Id;
                }

                part.SortOrder = ++sort;
                part.LastModified = now;
            }

            target.LastModified = now;
            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            graph = await LoadAsync(projectId, cancellationToken);
            return Detail(graph!, Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> SetLotSplitAsync(int ownerIdentityId, Guid projectId, Guid lotId, bool splitBidding, CancellationToken cancellationToken)
        {
            var graph = await LoadOwnedAsync(ownerIdentityId, projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            var membership = graph.Memberships.FirstOrDefault(row => row.BidLot?.PublicId == lotId);
            if (membership == null)
            {
                return Missing();
            }

            if (splitBidding && !graph.Project.AllowSplitBidding)
            {
                return Problem(400, "Turn on split bidding for the project first.");
            }

            membership.SplitBidding = splitBidding;
            membership.LastModified = DateTime.UtcNow;
            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            return Detail(graph, Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> AddPackageAsync(int ownerIdentityId, Guid projectId, BuyerProjectPackageRequest request, CancellationToken cancellationToken)
        {
            var graph = await LoadOwnedAsync(ownerIdentityId, projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            var name = Clean(request.Name, 200);
            if (name == null)
            {
                return Problem(400, "Name is required.");
            }

            var lotIds = (request.LotIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
            if (lotIds.Count == 0)
            {
                return Problem(400, "lotIds is required.");
            }

            var memberships = new List<BuyerProjectLot>();
            foreach (var lotId in lotIds)
            {
                var membership = graph.Memberships.FirstOrDefault(row => row.BidLot?.PublicId == lotId);
                if (membership?.BidLot == null)
                {
                    return Problem(400, "A lot in the package is not on this project.");
                }

                memberships.Add(membership);
            }

            var package = new BuyerProjectPackage
            {
                PublicId = Guid.NewGuid(),
                Name = name,
                Kind = BuyerProjectPackageKinds.Set,
                SortOrder = graph.Project.Packages.Count
            };
            foreach (var membership in memberships)
            {
                package.PackageLots.Add(new BuyerProjectPackageLot { BidLot = membership.BidLot });
            }

            graph.Project.Packages.Add(package);
            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            graph = await LoadAsync(projectId, cancellationToken);
            return Detail(graph!, Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> RemovePackageAsync(int ownerIdentityId, Guid projectId, Guid packageId, CancellationToken cancellationToken)
        {
            var graph = await LoadOwnedAsync(ownerIdentityId, projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            var package = graph.Project.Packages.FirstOrDefault(row => row.PublicId == packageId && !row.IsRemoved);
            if (package == null)
            {
                return Missing();
            }

            if (package.Kind == BuyerProjectPackageKinds.Whole)
            {
                return Problem(400, "Turn off offerWholePackage to remove the whole-package option.");
            }

            if (graph.Bids.Any(bid => bid.BuyerProjectPackageId == package.Id && bid.Status != BuyerProjectBidStatuses.Withdrawn))
            {
                return Problem(400, "Withdraw bids on this package before removing it.");
            }

            package.IsRemoved = true;
            package.LastModified = DateTime.UtcNow;
            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            graph = await LoadAsync(projectId, cancellationToken);
            return Detail(graph!, Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> ListAsync(int ownerIdentityId, DateTime? updatedSince, string? ifNoneMatch, int page, int pageSize, CancellationToken cancellationToken)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize < 1 ? 25 : Math.Min(pageSize, 50);
            var rows = await _db.BuyerProjects.AsNoTracking()
                .Where(row => row.OwnerIdentityId == ownerIdentityId && !row.IsRemoved)
                .OrderByDescending(row => row.LastModified)
                .ToListAsync(cancellationToken);
            var newest = rows.Count == 0 ? (DateTime?)null : rows.Max(row => row.LastModified);
            var etag = BidLotEtag.FormatList(newest);
            if (BidLotEtag.IsNotModified(ifNoneMatch, etag, updatedSince, newest ?? DateTime.MinValue))
            {
                return new BuyerProjectResult { StatusCode = 304, ETag = etag, NotModified = true };
            }

            var pageRows = rows.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            var summaries = new List<BuyerProjectSummary>();
            foreach (var row in pageRows)
            {
                summaries.Add(await SummaryAsync(row, includeClientReference: true, cancellationToken));
            }

            return new BuyerProjectResult
            {
                List = new BuyerProjectListResponse { Projects = summaries, Page = page, PageSize = pageSize },
                ETag = etag
            };
        }

        public async Task<BuyerProjectResult> ListShopAsync(DateTime? updatedSince, string? ifNoneMatch, int page, int pageSize, CancellationToken cancellationToken)
        {
            page = page < 1 ? 1 : page;
            pageSize = pageSize < 1 ? 25 : Math.Min(pageSize, 50);
            var rows = await _db.BuyerProjects.AsNoTracking()
                .Where(row => row.PublishedAt != null && !row.IsRemoved)
                .OrderByDescending(row => row.LastModified)
                .ToListAsync(cancellationToken);
            var newest = rows.Count == 0 ? (DateTime?)null : rows.Max(row => row.LastModified);
            var etag = BidLotEtag.FormatList(newest);
            if (BidLotEtag.IsNotModified(ifNoneMatch, etag, updatedSince, newest ?? DateTime.MinValue))
            {
                return new BuyerProjectResult { StatusCode = 304, ETag = etag, NotModified = true };
            }

            var summaries = new List<BuyerProjectSummary>();
            foreach (var row in rows.Skip((page - 1) * pageSize).Take(pageSize))
            {
                var summary = await SummaryAsync(row, includeClientReference: false, cancellationToken);
                summary.ClientReference = null;
                summaries.Add(summary);
            }

            return new BuyerProjectResult
            {
                List = new BuyerProjectListResponse { Projects = summaries, Page = page, PageSize = pageSize },
                ETag = etag
            };
        }

        public Task<BuyerProjectResult> GetAsync(int ownerIdentityId, Guid projectId, string? ifNoneMatch, DateTime? updatedSince, CancellationToken cancellationToken)
        {
            return ReadAsync(projectId, ifNoneMatch, updatedSince, graph => graph.Project.OwnerIdentityId == ownerIdentityId, Audience.Buyer, null, cancellationToken);
        }

        public Task<BuyerProjectResult> GetShopAsync(int workshopId, Guid projectId, string? ifNoneMatch, DateTime? updatedSince, CancellationToken cancellationToken)
        {
            return ReadAsync(projectId, ifNoneMatch, updatedSince, graph => graph.Project.PublishedAt != null, Audience.Shop, workshopId, cancellationToken);
        }

        public Task<BuyerProjectResult> GetAdminAsync(Guid projectId, string? ifNoneMatch, DateTime? updatedSince, CancellationToken cancellationToken)
        {
            return ReadAsync(projectId, ifNoneMatch, updatedSince, _ => true, Audience.Admin, null, cancellationToken);
        }

        public async Task<BuyerProjectResult> StatusAsync(int ownerIdentityId, Guid projectId, string? ifNoneMatch, DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var graph = await LoadOwnedAsync(ownerIdentityId, projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            var gate = Gate(graph, ifNoneMatch, updatedSince);
            if (gate != null)
            {
                return gate;
            }

            return new BuyerProjectResult { Status = MapStatus(graph), ETag = Etag(graph) };
        }

        public async Task<BuyerProjectResult> CompareAsync(int ownerIdentityId, Guid projectId, string? ifNoneMatch, DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var graph = await LoadOwnedAsync(ownerIdentityId, projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            var gate = Gate(graph, ifNoneMatch, updatedSince);
            if (gate != null)
            {
                return gate;
            }

            return new BuyerProjectResult { Comparison = BuildComparison(graph, DateTime.UtcNow), ETag = Etag(graph) };
        }

        public async Task<BuyerProjectResult> SubmitBidAsync(int workshopId, Guid projectId, BuyerProjectBidRequest request, CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null || graph.Project.PublishedAt == null)
            {
                return Missing();
            }

            if (!BuyerProjectBidScopes.TryNormalize(request.Scope, out var scope))
            {
                return Problem(400, "Scope must be part, lot, or package.");
            }

            if (request.Amount == null || !BuyerBidMoney.IsValidAmount(request.Amount.Value))
            {
                return Problem(400, "Amount is required, in cents, from 0 to 100000000.");
            }

            if (request.EstimatedShipping.HasValue && !BuyerBidMoney.IsValidAmount(request.EstimatedShipping.Value))
            {
                return Problem(400, "estimatedShipping must be a non-negative amount in cents, or omitted.");
            }

            var leadDays = request.LeadTimeDays ?? request.LeadDays;
            if (leadDays == null || leadDays < 0 || leadDays > 3650)
            {
                return Problem(400, "Lead days must be from 0 to 3650.");
            }

            var currency = ProjectComparison.NormalizeCurrency(request.Currency ?? graph.Project.Currency);
            if (!string.Equals(currency, graph.Project.Currency, StringComparison.Ordinal))
            {
                return Problem(400, "Currency must match the project currency. Prices are not converted.");
            }

            if (request.Notes != null && request.Notes.Trim().Length > 4000)
            {
                return Problem(400, "Notes are longer than 4000 characters.");
            }

            var percent = PricingPercent();
            var bid = new BuyerProjectBid
            {
                PublicId = Guid.NewGuid(),
                WorkshopId = workshopId,
                Scope = scope,
                Amount = request.Amount.Value,
                MarkupPercent = percent,
                BuyerAmount = BuyerPriceMath.Apply(request.Amount.Value, percent),
                EstimatedShipping = request.EstimatedShipping,
                Currency = currency,
                LeadDays = leadDays.Value,
                Notes = Clean(request.Notes, 4000),
                Status = BuyerProjectBidStatuses.Submitted,
                SubmittedAt = DateTime.UtcNow
            };

            if (scope == BuyerProjectBidScopes.Package)
            {
                if (request.PartId != null || (request.PartIds != null && request.PartIds.Count > 0))
                {
                    return Problem(400, "A package bid covers every part in the package. Leave partIds out.");
                }

                var package = graph.Project.Packages.FirstOrDefault(row => row.PublicId == request.PackageId && !row.IsRemoved);
                if (package == null)
                {
                    return Problem(404, "Package was not found.");
                }

                if (package.Kind == BuyerProjectPackageKinds.Whole && !graph.Project.OfferWholePackage)
                {
                    return Problem(400, "This project is not offering a whole-package bid.");
                }

                var parts = PartsInPackage(graph, package);
                if (parts.Count == 0)
                {
                    return Problem(400, "The package has no parts.");
                }

                var breakdownError = ApplyBreakdown(graph, package, bid, request.LotBreakdown, request.Amount.Value, percent);
                if (breakdownError != null)
                {
                    return Problem(400, breakdownError);
                }

                if (OpenBidExists(graph, workshopId, scope, package.Id, null, null))
                {
                    return Problem(409, "Withdraw the current bid before submitting another.");
                }

                bid.Package = package;
                bid.BuyerProjectPackageId = package.Id;
                Cover(bid, parts);
            }
            else if (scope == BuyerProjectBidScopes.Lot)
            {
                if (request.PartId != null)
                {
                    return Problem(400, "Send partIds for a lot bid.");
                }

                var membership = graph.Memberships.FirstOrDefault(row => row.BidLot?.PublicId == request.LotId);
                if (membership?.BidLot == null)
                {
                    return Problem(404, "Lot was not found.");
                }

                if (!SplitOpen(graph, membership))
                {
                    return Problem(400, "This lot is not open for split bidding.");
                }

                var requested = (request.PartIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
                if (requested.Count == 0)
                {
                    return Problem(400, "A lot bid must list the parts it covers. Partial coverage is allowed.");
                }

                var parts = new List<BidLotPart>();
                foreach (var partId in requested)
                {
                    var part = graph.Parts.FirstOrDefault(row => row.PublicId == partId && row.BidLotId == membership.BidLotId);
                    if (part == null)
                    {
                        return Problem(400, "Every part must belong to the lot.");
                    }

                    parts.Add(part);
                }

                if (OpenBidExists(graph, workshopId, scope, null, membership.BidLotId, null))
                {
                    return Problem(409, "Withdraw the current bid before submitting another.");
                }

                bid.BidLot = membership.BidLot;
                bid.BidLotId = membership.BidLotId;
                Cover(bid, parts);
            }
            else
            {
                if (request.PartIds != null && request.PartIds.Count > 0)
                {
                    return Problem(400, "A part bid covers one part. Send partId.");
                }

                var part = graph.Parts.FirstOrDefault(row => row.PublicId == request.PartId);
                if (part == null)
                {
                    return Problem(404, "Part was not found.");
                }

                var membership = graph.Memberships.FirstOrDefault(row => row.BidLotId == part.BidLotId);
                if (membership == null || !SplitOpen(graph, membership))
                {
                    return Problem(400, "This lot is not open for split bidding.");
                }

                if (OpenBidExists(graph, workshopId, scope, null, null, part.Id))
                {
                    return Problem(409, "Withdraw the current bid before submitting another.");
                }

                bid.BidLotId = part.BidLotId;
                Cover(bid, [part]);
            }

            graph.Project.Bids.Add(bid);
            graph.Bids.Add(bid);
            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            graph = await LoadAsync(projectId, cancellationToken);
            var saved = graph!.Bids.Single(row => row.PublicId == bid.PublicId);
            await NotifyAsync(graph.Project.OwnerIdentityId, "project.bid_received", new
            {
                projectId = graph.Project.PublicId,
                bidId = saved.PublicId,
                scope = saved.Scope,
                amount = saved.BuyerAmount,
                currency = saved.Currency,
                leadTimeDays = saved.LeadDays,
                leadDays = saved.LeadDays,
                estimatedShipping = saved.EstimatedShipping,
                supplierLabel = ProjectSupplierLabels.For(saved.WorkshopId, WorkshopIds(graph))
            }, cancellationToken);
            return new BuyerProjectResult
            {
                StatusCode = 201,
                Bid = MapBid(graph, saved, Audience.Shop, workshopId),
                ETag = Etag(graph)
            };
        }

        public async Task<BuyerProjectResult> WithdrawBidAsync(int workshopId, Guid projectId, Guid bidId, CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null || graph.Project.PublishedAt == null)
            {
                return Missing();
            }

            var bid = graph.Bids.FirstOrDefault(row => row.PublicId == bidId && row.WorkshopId == workshopId);
            if (bid == null)
            {
                return Missing();
            }

            if (bid.Status != BuyerProjectBidStatuses.Submitted)
            {
                return Problem(400, "Only a submitted bid can be withdrawn.");
            }

            bid.Status = BuyerProjectBidStatuses.Withdrawn;
            bid.LastModified = DateTime.UtcNow;
            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            return new BuyerProjectResult { Bid = MapBid(graph, bid, Audience.Shop, workshopId), ETag = Etag(graph) };
        }

        public async Task<BuyerProjectResult> DeclineBidAsync(int ownerIdentityId, Guid projectId, Guid bidId, string? reason, CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null || graph.Project.OwnerIdentityId != ownerIdentityId)
            {
                return Missing();
            }

            var bid = graph.Bids.FirstOrDefault(row => row.PublicId == bidId);
            if (bid == null)
            {
                return Missing();
            }

            if (bid.Status == BuyerProjectBidStatuses.Declined)
            {
                return Detail(graph, Audience.Buyer, null);
            }

            if (bid.Status != BuyerProjectBidStatuses.Submitted)
            {
                return Problem(400, "Only a submitted bid can be declined.");
            }

            var cleaned = CleanReason(reason);
            if (cleaned.Error != null)
            {
                return Problem(400, cleaned.Error);
            }

            bid.Status = BuyerProjectBidStatuses.Declined;
            bid.DeclineReason = cleaned.Value;
            bid.DeclinedAt = DateTime.UtcNow;
            bid.LastModified = bid.DeclinedAt.Value;
            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            await NotifyDeclineAsync(graph, bid, cancellationToken);
            return Detail(graph, Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> DeclineLotAsync(int ownerIdentityId, Guid projectId, Guid lotId, string? reason, CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null || graph.Project.OwnerIdentityId != ownerIdentityId)
            {
                return Missing();
            }

            var membership = graph.Memberships.FirstOrDefault(row => row.BidLot?.PublicId == lotId);
            if (membership == null)
            {
                return Missing();
            }

            var cleaned = CleanReason(reason);
            if (cleaned.Error != null)
            {
                return Problem(400, cleaned.Error);
            }

            var fresh = graph.Bids.Where(row => row.BidLotId == membership.BidLotId && row.Status == BuyerProjectBidStatuses.Submitted).ToList();
            var now = DateTime.UtcNow;
            foreach (var bid in fresh)
            {
                bid.Status = BuyerProjectBidStatuses.Declined;
                bid.DeclineReason = cleaned.Value;
                bid.DeclinedAt = now;
                bid.LastModified = now;
            }

            if (fresh.Count > 0)
            {
                Record(graph);
                await _db.SaveChangesAsync(cancellationToken);
                foreach (var bid in fresh)
                {
                    await NotifyDeclineAsync(graph, bid, cancellationToken);
                }
            }

            return Detail(graph, Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> AwardAsync(Guid projectId, Guid bidId, int awardedByIdentityId, bool onBehalfOfBuyer, int? ownerIdentityId, CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            if (!onBehalfOfBuyer && (ownerIdentityId == null || graph.Project.OwnerIdentityId != ownerIdentityId.Value))
            {
                return Missing();
            }

            var bid = graph.Bids.FirstOrDefault(row => row.PublicId == bidId);
            if (bid == null)
            {
                return Missing();
            }

            var blocked = await _orders.AwardBlockedReasonAsync(graph.Project.Id, cancellationToken);
            if (blocked != null)
            {
                return Problem(400, blocked);
            }

            var snapshots = graph.Bids.Select(row => new AwardBidSnapshot
            {
                Id = row.PublicId.ToString("D"),
                Status = row.Status,
                PartIds = PartPublicIds(graph, row)
            }).ToList();
            var awardedParts = graph.Bids
                .Where(row => row.Status == BuyerProjectBidStatuses.Awarded)
                .SelectMany(row => PartPublicIds(graph, row))
                .ToHashSet(StringComparer.Ordinal);
            var decision = ProjectAwardPlanner.Decide(bid.PublicId.ToString("D"), snapshots, awardedParts);
            if (!decision.Ok)
            {
                return Problem(400, decision.Error!);
            }

            var now = DateTime.UtcNow;
            bid.Status = BuyerProjectBidStatuses.Awarded;
            bid.LastModified = now;
            foreach (var other in graph.Bids.Where(row => decision.CloseBidIds.Contains(row.PublicId.ToString("D"), StringComparer.Ordinal)))
            {
                other.Status = BuyerProjectBidStatuses.Closed;
                other.LastModified = now;
            }

            graph.Project.Awards.Add(new BuyerProjectAward
            {
                PublicId = Guid.NewGuid(),
                Bid = bid,
                AwardedByIdentityId = awardedByIdentityId,
                OnBehalfOfBuyer = onBehalfOfBuyer,
                AwardedAt = now
            });
            foreach (var part in graph.Parts.Where(part => decision.AwardPartIds.Contains(part.PublicId.ToString("D"), StringComparer.Ordinal)))
            {
                part.Status = BidLotStatuses.Awarded;
                part.LastModified = now;
            }

            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            await _orders.SyncAwaitingPaymentAsync(graph.Project.Id, cancellationToken);
            var awardedBidId = bid.PublicId;
            graph = await LoadAsync(projectId, cancellationToken);
            var awardedBid = graph!.Bids.Single(row => row.PublicId == awardedBidId);
            await NotifyAsync(graph.Project.OwnerIdentityId, "project.awarded", new
            {
                projectId = graph.Project.PublicId,
                bidId = awardedBid.PublicId,
                scope = awardedBid.Scope,
                amount = awardedBid.BuyerAmount,
                currency = awardedBid.Currency,
                leadTimeDays = awardedBid.LeadDays,
                leadDays = awardedBid.LeadDays,
                estimatedShipping = awardedBid.EstimatedShipping,
                supplierLabel = ProjectSupplierLabels.For(awardedBid.WorkshopId, WorkshopIds(graph))
            }, cancellationToken);
            return Detail(graph, onBehalfOfBuyer ? Audience.Admin : Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> SetQuestionsAsync(Guid projectId, Guid partId, bool open, int? ownerIdentityId, bool admin, CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null || (!admin && graph.Project.OwnerIdentityId != ownerIdentityId))
            {
                return Missing();
            }

            var part = graph.Parts.FirstOrDefault(row => row.PublicId == partId);
            if (part == null)
            {
                return Missing();
            }

            var state = EnsureState(graph, part);
            state.QuestionsOpen = open;
            state.LastModified = DateTime.UtcNow;
            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            return Detail(graph, admin ? Audience.Admin : Audience.Buyer, null);
        }

        public async Task<BuyerProjectResult> SetProgressAsync(
            Guid projectId,
            Guid partId,
            string? status,
            int? ownerIdentityId,
            int? workshopId,
            bool admin,
            CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null)
            {
                return Missing();
            }

            var part = graph.Parts.FirstOrDefault(row => row.PublicId == partId);
            if (part == null)
            {
                return Missing();
            }

            var isOwner = ownerIdentityId.HasValue && graph.Project.OwnerIdentityId == ownerIdentityId.Value;
            if (!admin && !isOwner)
            {
                if (workshopId == null || graph.Project.PublishedAt == null)
                {
                    return Missing();
                }

                var winner = AwardedWorkshop(graph, part);
                if (winner != workshopId)
                {
                    return Problem(403, "Only the awarded shop can update this part.");
                }
            }

            if (!IsAwarded(graph, part))
            {
                return Problem(400, "Set progress after the part is awarded.");
            }

            var payable = graph.Project.Orders.FirstOrDefault(row => !row.IsRemoved);
            if (payable == null || payable.PaymentStatus is not (ProjectPaymentStatus.Paid or ProjectPaymentStatus.InProduction or ProjectPaymentStatus.Shipped))
            {
                return Problem(400, "Work starts after payment is confirmed.");
            }

            var next = (status ?? "").Trim();
            if (!ProjectCustomerStatus.IsProgress(next))
            {
                return Problem(400, "Progress status must be inProduction, shipped, or delivered.");
            }

            var state = EnsureState(graph, part);
            if (!ProjectCustomerStatus.CanAdvance(state.ProgressStatus, next))
            {
                return Problem(400, "Progress only moves forward.");
            }

            state.ProgressStatus = next;
            state.LastModified = DateTime.UtcNow;
            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            var audience = admin ? Audience.Admin : isOwner ? Audience.Buyer : Audience.Shop;
            return Detail(graph, audience, workshopId);
        }

        public async Task<bool> SetPublishedAsync(Guid projectId, bool publish, CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null)
            {
                return false;
            }

            var now = DateTime.UtcNow;
            graph.Project.PublishedAt = publish ? graph.Project.PublishedAt ?? now : null;
            graph.Project.LastModified = now;
            foreach (var membership in graph.Memberships)
            {
                if (membership.BidLot == null)
                {
                    continue;
                }

                membership.BidLot.PublishedAt = publish ? membership.BidLot.PublishedAt ?? now : null;
                membership.BidLot.LastModified = now;
            }

            Record(graph);
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }

        private async Task<BuyerProjectResult> ReadAsync(
            Guid projectId,
            string? ifNoneMatch,
            DateTime? updatedSince,
            Func<Graph, bool> visible,
            Audience audience,
            int? workshopId,
            CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null || !visible(graph))
            {
                return Missing();
            }

            var gate = Gate(graph, ifNoneMatch, updatedSince);
            if (gate != null)
            {
                return gate;
            }

            return Detail(graph, audience, workshopId);
        }

        private static BuyerProjectResult? Gate(Graph graph, string? ifNoneMatch, DateTime? updatedSince)
        {
            var etag = Etag(graph);
            if (BidLotEtag.IsNotModified(ifNoneMatch, etag, updatedSince, Stamp(graph)))
            {
                return new BuyerProjectResult { StatusCode = 304, ETag = etag, NotModified = true };
            }

            return null;
        }

        private BuyerProjectResult Detail(Graph graph, Audience audience, int? workshopId)
        {
            var project = Map(graph, audience, workshopId);
            project.ProjectOrdersEnabled = _ordersEnabled;
            if (audience != Audience.Shop)
            {
                var payable = graph.Project.Orders.Where(row => !row.IsRemoved).OrderByDescending(row => row.CreatedDate).FirstOrDefault();
                project.PaymentStatus = payable?.PaymentStatus;
                project.AmountDue = payable == null
                    ? null
                    : BuyerOrderTotal.Sum(payable.Lines.Where(row => !row.IsRemoved).Select(row => (row.BuyerAmount, row.EstimatedShipping)));
                project.HostedInvoiceUrl = payable?.HostedInvoiceUrl;
            }

            return new BuyerProjectResult { Project = project, ETag = Etag(graph) };
        }

        private async Task NotifyAsync(int ownerIdentityId, string eventType, object data, CancellationToken cancellationToken)
        {
            if (_notifier == null)
            {
                return;
            }

            await _notifier.PublishAsync(ownerIdentityId, eventType, data, cancellationToken);
        }

        private async Task<string?> SetWholePackageAsync(Graph graph, bool offer, CancellationToken cancellationToken)
        {
            graph.Project.OfferWholePackage = offer;
            var existing = await _db.BuyerProjectPackages
                .FirstOrDefaultAsync(row => row.BuyerProjectId == graph.Project.Id && row.Kind == BuyerProjectPackageKinds.Whole, cancellationToken);
            if (offer)
            {
                if (existing == null)
                {
                    graph.Project.Packages.Add(WholePackage());
                }
                else
                {
                    existing.IsRemoved = false;
                    existing.LastModified = DateTime.UtcNow;
                    if (graph.Project.Packages.All(row => row.Id != existing.Id))
                    {
                        graph.Project.Packages.Add(existing);
                    }
                }

                return null;
            }

            if (existing == null || existing.IsRemoved)
            {
                return null;
            }

            if (graph.Bids.Any(bid => bid.BuyerProjectPackageId == existing.Id && bid.Status != BuyerProjectBidStatuses.Withdrawn))
            {
                graph.Project.OfferWholePackage = true;
                return "Withdraw bids on the whole package before turning it off.";
            }

            existing.IsRemoved = true;
            existing.LastModified = DateTime.UtcNow;
            return null;
        }

        private static BuyerProjectPackage WholePackage()
        {
            return new BuyerProjectPackage
            {
                PublicId = Guid.NewGuid(),
                Name = "Whole package",
                Kind = BuyerProjectPackageKinds.Whole,
                SortOrder = 0
            };
        }

        private async Task<Graph?> LoadOwnedAsync(int ownerIdentityId, Guid projectId, CancellationToken cancellationToken)
        {
            var graph = await LoadAsync(projectId, cancellationToken);
            if (graph == null || graph.Project.OwnerIdentityId != ownerIdentityId)
            {
                return null;
            }

            return graph;
        }

        private async Task<Graph?> LoadAsync(Guid projectId, CancellationToken cancellationToken)
        {
            var project = await _db.BuyerProjects
                .Include(row => row.Orders).ThenInclude(row => row.Lines)
                .Include(row => row.Lots).ThenInclude(row => row.BidLot)
                .Include(row => row.Packages).ThenInclude(row => row.PackageLots).ThenInclude(row => row.BidLot)
                .Include(row => row.Awards)
                .FirstOrDefaultAsync(row => row.PublicId == projectId && !row.IsRemoved, cancellationToken);
            if (project == null)
            {
                return null;
            }

            var memberships = project.Lots.Where(row => !row.IsRemoved && row.BidLot != null && !row.BidLot.IsRemoved).ToList();
            var lotIds = memberships.Select(row => row.BidLotId).ToList();
            var parts = await _db.BidLotParts.Where(part => lotIds.Contains(part.BidLotId) && !part.IsRemoved).ToListAsync(cancellationToken);
            var bids = await _db.BuyerProjectBids
                .Include(row => row.CoveredParts)
                .Include(row => row.LotAmounts)
                .Where(row => row.BuyerProjectId == project.Id && !row.IsRemoved)
                .ToListAsync(cancellationToken);
            var states = await _db.BuyerProjectPartStates.Where(row => row.BuyerProjectId == project.Id && !row.IsRemoved).ToListAsync(cancellationToken);
            var events = await _db.BuyerProjectPartEvents
                .Where(row => row.BuyerProjectId == project.Id && !row.IsRemoved)
                .OrderBy(row => row.At)
                .ThenBy(row => row.Id)
                .ToListAsync(cancellationToken);
            var workshopIds = bids.Select(row => row.WorkshopId).Distinct().ToList();
            var shops = await _db.Set<Workshop>().Include(row => row.Address)
                .Where(row => workshopIds.Contains(row.Id))
                .ToListAsync(cancellationToken);

            return new Graph
            {
                Project = project,
                Memberships = memberships,
                Parts = parts,
                Bids = bids,
                States = states,
                Events = events,
                Awards = project.Awards.Where(row => !row.IsRemoved).ToList(),
                Shops = shops.ToDictionary(row => row.Id, row => new ShopFace
                {
                    Name = string.IsNullOrWhiteSpace(row.Name) ? "Shop" : row.Name.Trim(),
                    City = row.Address?.City,
                    State = row.Address?.State
                })
            };
        }

        private void Record(Graph graph)
        {
            var now = DateTime.UtcNow;
            foreach (var part in graph.Parts)
            {
                var status = Compute(graph, part);
                var state = EnsureState(graph, part);
                if (!string.Equals(state.CustomerStatus, status, StringComparison.Ordinal))
                {
                    state.CustomerStatus = status;
                    state.LastModified = now;
                    var timeline = new BuyerProjectPartEvent
                    {
                        BidLotPart = part,
                        BidLotPartId = part.Id,
                        Status = status,
                        At = now
                    };
                    graph.Project.PartEvents.Add(timeline);
                    graph.Events.Add(timeline);
                }

                if (ProjectCustomerStatus.Rank(status) >= ProjectCustomerStatus.Rank(ProjectCustomerStatus.Awarded))
                {
                    part.Status = BidLotStatuses.Awarded;
                    part.LastModified = now;
                }
            }

            graph.Project.Status = ProjectCustomerStatus.Rollup(graph.Parts.Select(part => Compute(graph, part)));
            graph.Project.LastModified = now;
        }

        private BuyerProjectPartState EnsureState(Graph graph, BidLotPart part)
        {
            var state = graph.States.FirstOrDefault(row => row.BidLotPartId == part.Id && !row.IsRemoved);
            if (state != null)
            {
                return state;
            }

            state = new BuyerProjectPartState { BidLotPart = part, BidLotPartId = part.Id };
            graph.Project.PartStates.Add(state);
            graph.States.Add(state);
            return state;
        }

        private static string Compute(Graph graph, BidLotPart part)
        {
            var state = graph.States.FirstOrDefault(row => row.BidLotPartId == part.Id && !row.IsRemoved);
            return ProjectCustomerStatus.ForPart(
                graph.Project.PublishedAt != null,
                state?.QuestionsOpen == true,
                graph.Bids.Any(bid => bid.Status == BuyerProjectBidStatuses.Submitted && Covers(bid, part.Id)),
                IsAwarded(graph, part),
                state?.ProgressStatus);
        }

        private static bool IsAwarded(Graph graph, BidLotPart part)
        {
            return graph.Bids.Any(bid => bid.Status == BuyerProjectBidStatuses.Awarded && Covers(bid, part.Id));
        }

        private static int? AwardedWorkshop(Graph graph, BidLotPart part)
        {
            return graph.Bids.FirstOrDefault(bid => bid.Status == BuyerProjectBidStatuses.Awarded && Covers(bid, part.Id))?.WorkshopId;
        }

        private static bool Covers(BuyerProjectBid bid, int partId)
        {
            return bid.CoveredParts.Any(row => row.BidLotPartId == partId && !row.IsRemoved);
        }

        private static bool SplitOpen(Graph graph, BuyerProjectLot membership)
        {
            return graph.Project.AllowSplitBidding && membership.SplitBidding;
        }

        private static bool OpenBidExists(Graph graph, int workshopId, string scope, int? packageId, int? lotId, int? partId)
        {
            return graph.Bids.Any(bid =>
                bid.WorkshopId == workshopId
                && bid.Status == BuyerProjectBidStatuses.Submitted
                && bid.Scope == scope
                && (packageId == null || bid.BuyerProjectPackageId == packageId)
                && (lotId == null || bid.BidLotId == lotId)
                && (partId == null || Covers(bid, partId.Value)));
        }

        private static void Cover(BuyerProjectBid bid, IEnumerable<BidLotPart> parts)
        {
            foreach (var part in parts)
            {
                bid.CoveredParts.Add(new BuyerProjectBidPart { BidLotPart = part, BidLotPartId = part.Id });
            }
        }

        private List<BidLotPart> PartsInPackage(Graph graph, BuyerProjectPackage package)
        {
            var lotIds = PackageLotIds(graph, package);
            return graph.Parts.Where(part => lotIds.Contains(part.BidLotId)).OrderBy(part => part.SortOrder).ThenBy(part => part.PartNumber).ToList();
        }

        private static HashSet<int> PackageLotIds(Graph graph, BuyerProjectPackage package)
        {
            if (package.Kind == BuyerProjectPackageKinds.Whole)
            {
                return graph.Memberships.Select(row => row.BidLotId).ToHashSet();
            }

            var memberLots = graph.Memberships.Select(row => row.BidLotId).ToHashSet();
            return package.PackageLots
                .Where(row => !row.IsRemoved && memberLots.Contains(row.BidLotId))
                .Select(row => row.BidLotId)
                .ToHashSet();
        }

        private static string? ApplyBreakdown(Graph graph, BuyerProjectPackage package, BuyerProjectBid bid, List<BuyerProjectLotAmountModel>? breakdown, decimal amount, decimal percent)
        {
            if (breakdown == null || breakdown.Count == 0)
            {
                return null;
            }

            var lotIds = PackageLotIds(graph, package);
            var seen = new HashSet<int>();
            decimal sum = 0;
            foreach (var row in breakdown)
            {
                if (!BuyerBidMoney.IsValidAmount(row.Amount))
                {
                    return "Each lot amount must be a non-negative amount in cents.";
                }

                var membership = graph.Memberships.FirstOrDefault(item => item.BidLot?.PublicId == row.LotId);
                if (membership == null || !lotIds.Contains(membership.BidLotId))
                {
                    return "Lot breakdown must use lots in the package.";
                }

                if (!seen.Add(membership.BidLotId))
                {
                    return "Lot breakdown lists a lot more than once.";
                }

                bid.LotAmounts.Add(new BuyerProjectBidLotAmount
                {
                    BidLotId = membership.BidLotId,
                    BidLot = membership.BidLot,
                    Amount = row.Amount,
                    BuyerAmount = BuyerPriceMath.Apply(row.Amount, percent)
                });
                sum += row.Amount;
            }

            if (seen.Count != lotIds.Count || sum != amount)
            {
                return "Lot breakdown must include every lot in the package and add up to the package amount.";
            }

            return null;
        }

        private static List<string> PartPublicIds(Graph graph, BuyerProjectBid bid)
        {
            var ids = graph.Parts.ToDictionary(part => part.Id, part => part.PublicId.ToString("D"));
            return bid.CoveredParts
                .Where(row => !row.IsRemoved && ids.ContainsKey(row.BidLotPartId))
                .Select(row => ids[row.BidLotPartId])
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        private ProjectComparisonResult BuildComparison(Graph graph, DateTime generatedAt)
        {
            var labels = WorkshopIds(graph);
            var lots = graph.Memberships
                .OrderBy(row => row.SortOrder)
                .ThenBy(row => row.BidLot!.PublicId)
                .Select(row => new ComparisonLot
                {
                    Id = row.BidLot!.PublicId.ToString("D"),
                    Name = row.BidLot.Name,
                    SortOrder = row.SortOrder,
                    SplitBidding = row.SplitBidding,
                    Parts = graph.Parts.Where(part => part.BidLotId == row.BidLotId)
                        .OrderBy(part => part.SortOrder)
                        .Select(part => new ComparisonPart { Id = part.PublicId.ToString("D"), PartNumber = part.PartNumber })
                        .ToList()
                })
                .ToList();
            var packages = graph.Project.Packages.Where(row => !row.IsRemoved)
                .OrderBy(row => row.SortOrder)
                .Select(row => new ComparisonPackage
                {
                    Id = row.PublicId.ToString("D"),
                    Name = row.Name,
                    Kind = row.Kind,
                    SortOrder = row.SortOrder,
                    LotIds = PackageLotIds(graph, row)
                        .Select(id => graph.Memberships.First(item => item.BidLotId == id).BidLot!.PublicId.ToString("D"))
                        .OrderBy(id => id, StringComparer.Ordinal)
                        .ToList()
                })
                .ToList();
            var lotPublic = graph.Memberships.ToDictionary(row => row.BidLotId, row => row.BidLot!.PublicId.ToString("D"));
            var packagePublic = graph.Project.Packages.ToDictionary(row => row.Id, row => row.PublicId.ToString("D"));
            var partPublic = graph.Parts.ToDictionary(part => part.Id, part => part.PublicId.ToString("D"));
            var bids = graph.Bids.Select(bid => new ComparisonBid
            {
                Id = bid.PublicId.ToString("D"),
                Scope = bid.Scope,
                LotId = bid.BidLotId is int lotId && lotPublic.TryGetValue(lotId, out var lotValue) ? lotValue : null,
                PackageId = bid.BuyerProjectPackageId is int packageId && packagePublic.TryGetValue(packageId, out var packageValue) ? packageValue : null,
                SupplierLabel = ProjectSupplierLabels.For(bid.WorkshopId, labels),
                Amount = bid.BuyerAmount,
                EstimatedShipping = bid.EstimatedShipping,
                LeadDays = bid.LeadDays,
                Currency = bid.Currency,
                Status = bid.Status,
                Notes = bid.Notes,
                PartIds = bid.CoveredParts.Where(row => partPublic.ContainsKey(row.BidLotPartId)).Select(row => partPublic[row.BidLotPartId]).ToList(),
                LotBreakdown = bid.LotAmounts.Where(row => lotPublic.ContainsKey(row.BidLotId))
                    .Select(row => new ComparisonLotAmount { LotId = lotPublic[row.BidLotId], Amount = row.BuyerAmount })
                    .ToList()
            }).ToList();

            return ProjectComparison.Compare(new ProjectComparisonInput
            {
                Currency = graph.Project.Currency,
                AllowSplitBidding = graph.Project.AllowSplitBidding,
                Lots = lots,
                Packages = packages,
                Bids = bids
            }, generatedAt);
        }

        private static BuyerProjectDetail Map(Graph graph, Audience audience, int? workshopId)
        {
            var includePostal = audience != Audience.Shop;
            var lots = graph.Memberships
                .OrderBy(row => row.SortOrder)
                .ThenBy(row => row.BidLot!.PublicId)
                .Select(row =>
                {
                    var parts = graph.Parts.Where(part => part.BidLotId == row.BidLotId).OrderBy(part => part.SortOrder).ThenBy(part => part.PartNumber).ToList();
                    var statuses = parts.Select(part => Compute(graph, part)).ToList();
                    return new BuyerProjectLotModel
                    {
                        Id = row.BidLot!.PublicId,
                        Name = row.BidLot.Name,
                        Process = row.BidLot.Process,
                        Kind = row.BidLot.Kind,
                        BidLotStatus = row.BidLot.Status,
                        SplitBidding = graph.Project.AllowSplitBidding && row.SplitBidding,
                        Status = ProjectCustomerStatus.Rollup(statuses),
                        StatusCounts = ProjectCustomerStatus.Counts(statuses),
                        ShipTo = Ship(row.BidLot, includePostal),
                        SortOrder = row.SortOrder,
                        Parts = parts.Select(part => MapPart(graph, row.BidLot, part, includePostal)).ToList()
                    };
                })
                .ToList();
            var allStatuses = lots.SelectMany(lot => lot.Parts).Select(part => part.Status).ToList();
            return new BuyerProjectDetail
            {
                Id = graph.Project.PublicId,
                ReferenceNumber = graph.Project.ReferenceNumber,
                ClientReference = audience == Audience.Shop ? null : graph.Project.ClientReference,
                Name = graph.Project.Name,
                Notes = graph.Project.Notes,
                Currency = graph.Project.Currency,
                Status = ProjectCustomerStatus.Rollup(allStatuses),
                StatusCounts = ProjectCustomerStatus.Counts(allStatuses),
                AllowSplitBidding = graph.Project.AllowSplitBidding,
                OfferWholePackage = graph.Project.OfferWholePackage,
                PublishedAt = graph.Project.PublishedAt,
                CreatedAt = Utc(graph.Project.CreatedDate),
                UpdatedAt = Stamp(graph),
                Lots = lots,
                Packages = graph.Project.Packages.Where(row => !row.IsRemoved)
                    .OrderBy(row => row.SortOrder)
                    .Select(row => new BuyerProjectPackageModel
                    {
                        Id = row.PublicId,
                        Name = row.Name,
                        Kind = row.Kind,
                        LotIds = PackageLotIds(graph, row)
                            .Select(id => graph.Memberships.First(item => item.BidLotId == id).BidLot!.PublicId)
                            .OrderBy(id => id)
                            .ToList()
                    })
                    .ToList(),
                Bids = graph.Bids
                    .Where(bid => audience != Audience.Shop || bid.WorkshopId == workshopId)
                    .OrderBy(bid => bid.SubmittedAt)
                    .ThenBy(bid => bid.PublicId)
                    .Select(bid => MapBid(graph, bid, audience, workshopId))
                    .ToList()
            };
        }

        private static BuyerProjectPartModel MapPart(Graph graph, BidLot lot, BidLotPart part, bool includePostal)
        {
            var state = graph.States.FirstOrDefault(row => row.BidLotPartId == part.Id && !row.IsRemoved);
            return new BuyerProjectPartModel
            {
                Id = part.PublicId,
                LotId = lot.PublicId,
                PartNumber = part.PartNumber,
                PartName = part.PartName,
                Description = part.Description,
                Quantity = part.Quantity,
                Material = part.Material,
                Process = part.Process,
                Status = Compute(graph, part),
                QuestionsOpen = state?.QuestionsOpen == true,
                ProgressStatus = state?.ProgressStatus,
                ShipTo = PartShip(part, includePostal),
                UpdatedAt = Utc(part.LastModified),
                Timeline = graph.Events.Where(row => row.BidLotPartId == part.Id)
                    .OrderBy(row => row.At)
                    .ThenBy(row => row.Id)
                    .Select(row => new BuyerProjectTimelineEntry { Status = row.Status, At = Utc(row.At) })
                    .ToList()
            };
        }

        private static BuyerProjectBidModel MapBid(Graph graph, BuyerProjectBid bid, Audience audience, int? workshopId)
        {
            var showIdentity = audience == Audience.Admin;
            ShopFace? shop = null;
            if (showIdentity)
            {
                graph.Shops.TryGetValue(bid.WorkshopId, out shop);
            }

            var award = graph.Awards.FirstOrDefault(row => row.BuyerProjectBidId == bid.Id);
            var lotPublic = bid.BidLotId is int lotId
                ? graph.Memberships.FirstOrDefault(row => row.BidLotId == lotId)?.BidLot?.PublicId
                : null;
            var packagePublic = bid.BuyerProjectPackageId is int packageId
                ? graph.Project.Packages.FirstOrDefault(row => row.Id == packageId)?.PublicId
                : null;
            var partIds = graph.Parts.ToDictionary(part => part.Id, part => part.PublicId);
            return new BuyerProjectBidModel
            {
                Id = bid.PublicId,
                Scope = bid.Scope,
                LotId = lotPublic,
                PackageId = packagePublic,
                Status = bid.Status,
                SupplierLabel = audience == Audience.Shop ? "You" : ProjectSupplierLabels.For(bid.WorkshopId, WorkshopIds(graph)),
                AwardedSupplier = shop == null ? null : new AwardedSupplierModel { Name = shop.Name, City = shop.City, State = shop.State },
                Amount = audience == Audience.Shop ? bid.Amount : bid.BuyerAmount,
                EstimatedShipping = bid.EstimatedShipping,
                Currency = bid.Currency,
                LeadDays = bid.LeadDays,
                Notes = bid.Notes,
                DeclineReason = bid.DeclineReason,
                SubmittedAt = Utc(bid.SubmittedAt),
                AwardedAt = award == null ? null : Utc(award.AwardedAt),
                CoveredPartIds = bid.CoveredParts
                    .Where(row => partIds.ContainsKey(row.BidLotPartId))
                    .Select(row => partIds[row.BidLotPartId])
                    .Distinct()
                    .OrderBy(id => id)
                    .ToList(),
                LotBreakdown = bid.LotAmounts
                    .Select(row => new BuyerProjectLotAmountModel
                    {
                        LotId = graph.Memberships.First(item => item.BidLotId == row.BidLotId).BidLot!.PublicId,
                        Amount = audience == Audience.Shop ? row.Amount : row.BuyerAmount
                    })
                    .OrderBy(row => row.LotId)
                    .ToList()
            };
        }

        private static BuyerProjectStatusDocument MapStatus(Graph graph)
        {
            var detail = Map(graph, Audience.Buyer, null);
            return new BuyerProjectStatusDocument
            {
                Id = detail.Id,
                Status = detail.Status,
                StatusCounts = detail.StatusCounts,
                UpdatedAt = detail.UpdatedAt,
                Lots = detail.Lots.Select(lot => new BuyerProjectLotStatusModel
                {
                    Id = lot.Id,
                    Name = lot.Name,
                    Status = lot.Status,
                    StatusCounts = lot.StatusCounts,
                    Parts = lot.Parts.Select(part => new BuyerProjectPartStatusModel
                    {
                        Id = part.Id,
                        PartNumber = part.PartNumber,
                        Status = part.Status,
                        QuestionsOpen = part.QuestionsOpen,
                        Timeline = part.Timeline
                    }).ToList()
                }).ToList()
            };
        }

        private async Task<BuyerProjectSummary> SummaryAsync(BuyerProject project, bool includeClientReference, CancellationToken cancellationToken)
        {
            var memberships = await _db.BuyerProjectLots
                .Include(row => row.BidLot)
                .Where(row => row.BuyerProjectId == project.Id && !row.IsRemoved)
                .OrderBy(row => row.SortOrder)
                .ToListAsync(cancellationToken);
            var ship = memberships.Select(row => row.BidLot).FirstOrDefault(lot =>
                lot != null && (!string.IsNullOrWhiteSpace(lot.City) || !string.IsNullOrWhiteSpace(lot.State) || !string.IsNullOrWhiteSpace(lot.Country)));
            var lotIds = memberships.Select(row => row.BidLotId).ToList();
            var partCount = await _db.BidLotParts.CountAsync(part => lotIds.Contains(part.BidLotId) && !part.IsRemoved, cancellationToken);
            var bidCount = await _db.BuyerProjectBids.CountAsync(bid => bid.BuyerProjectId == project.Id && !bid.IsRemoved && bid.Status != BuyerProjectBidStatuses.Withdrawn, cancellationToken);
            return new BuyerProjectSummary
            {
                Id = project.PublicId,
                ReferenceNumber = project.ReferenceNumber,
                ClientReference = includeClientReference ? project.ClientReference : null,
                Name = project.Name,
                Status = project.Status,
                Currency = project.Currency,
                AllowSplitBidding = project.AllowSplitBidding,
                OfferWholePackage = project.OfferWholePackage,
                PublishedAt = project.PublishedAt,
                ShipToCity = ship?.City,
                ShipToState = ship?.State,
                ShipToCountry = ship?.Country,
                LotCount = lotIds.Count,
                PartCount = partCount,
                BidCount = bidCount,
                CreatedAt = Utc(project.CreatedDate),
                UpdatedAt = Utc(project.LastModified)
            };
        }

        private async Task<List<BidLot>?> LoadOwnedLotsAsync(int ownerIdentityId, IReadOnlyList<Guid>? ids, CancellationToken cancellationToken)
        {
            var distinct = (ids ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
            if (distinct.Count == 0)
            {
                return [];
            }

            var lots = await _db.BidLots
                .Where(lot => distinct.Contains(lot.PublicId) && lot.OwnerIdentityId == ownerIdentityId && !lot.IsRemoved)
                .ToListAsync(cancellationToken);
            if (lots.Count != distinct.Count)
            {
                return null;
            }

            return distinct.Select(id => lots.Single(lot => lot.PublicId == id)).ToList();
        }

        private async Task<HashSet<int>> AttachedLotIdsAsync(List<int> lotIds, CancellationToken cancellationToken)
        {
            if (lotIds.Count == 0)
            {
                return [];
            }

            var attached = await _db.BuyerProjectLots
                .Where(row => lotIds.Contains(row.BidLotId) && !row.IsRemoved)
                .Select(row => row.BidLotId)
                .ToListAsync(cancellationToken);
            return attached.ToHashSet();
        }

        private async Task<string> NextReferenceAsync(string prefix, IQueryable<string> existing, CancellationToken cancellationToken)
        {
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var chars = new char[5];
                for (var i = 0; i < chars.Length; i++)
                {
                    chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
                }

                var candidate = prefix + DateTime.UtcNow.ToString("yyMMdd") + "-" + new string(chars);
                if (!await existing.AnyAsync(value => value == candidate, cancellationToken)
                    && _db.BidLots.Local.All(lot => lot.ReferenceNumber != candidate)
                    && _db.BuyerProjects.Local.All(project => project.ReferenceNumber != candidate))
                {
                    return candidate;
                }
            }

            throw new InvalidOperationException("Could not generate a reference number.");
        }

        private static List<int> WorkshopIds(Graph graph)
        {
            return graph.Bids.Select(bid => bid.WorkshopId).Distinct().OrderBy(id => id).ToList();
        }

        private static BidLotShipTo? Ship(BidLot lot, bool includePostal)
        {
            if (string.IsNullOrWhiteSpace(lot.City) && string.IsNullOrWhiteSpace(lot.State) && string.IsNullOrWhiteSpace(lot.PostalCode) && string.IsNullOrWhiteSpace(lot.Country))
            {
                return null;
            }

            return new BidLotShipTo
            {
                City = lot.City,
                State = lot.State,
                Country = lot.Country,
                PostalCode = includePostal ? lot.PostalCode : null
            };
        }

        private static BidLotShipTo? PartShip(BidLotPart part, bool includePostal)
        {
            if (string.IsNullOrWhiteSpace(part.City) && string.IsNullOrWhiteSpace(part.State) && string.IsNullOrWhiteSpace(part.PostalCode) && string.IsNullOrWhiteSpace(part.Country))
            {
                return null;
            }

            return new BidLotShipTo
            {
                City = part.City,
                State = part.State,
                Country = part.Country,
                PostalCode = includePostal ? part.PostalCode : null
            };
        }

        private static DateTime Stamp(Graph graph)
        {
            var dates = new List<DateTime> { graph.Project.LastModified, graph.Project.CreatedDate };
            dates.AddRange(graph.Memberships.Select(row => row.LastModified));
            dates.AddRange(graph.Memberships.Where(row => row.BidLot != null).Select(row => row.BidLot!.LastModified));
            dates.AddRange(graph.Parts.Select(row => row.LastModified));
            dates.AddRange(graph.Bids.Select(row => row.LastModified));
            dates.AddRange(graph.States.Select(row => row.LastModified));
            dates.AddRange(graph.Events.Select(row => row.At));
            dates.AddRange(graph.Awards.Select(row => row.AwardedAt));
            dates.AddRange(graph.Project.Packages.Select(row => row.LastModified));
            return Utc(dates.Max());
        }

        private static string Etag(Graph graph)
        {
            return BidLotEtag.Format(graph.Project.PublicId, Stamp(graph));
        }

        private static DateTime Utc(DateTime value)
        {
            return value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }

        private static string? Clean(string? value, int max)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var trimmed = value.Trim();
            return trimmed.Length > max ? null : trimmed;
        }

        private static bool TryCurrency(string? value, out string currency, out string? error)
        {
            currency = ProjectComparison.NormalizeCurrency(string.IsNullOrWhiteSpace(value) ? "usd" : value);
            if (currency.Length is < 3 or > 8 || currency.Any(ch => ch is < 'a' or > 'z'))
            {
                error = "Currency must be 3 to 8 letters.";
                currency = "usd";
                return false;
            }

            error = null;
            return true;
        }

        private decimal PricingPercent()
        {
            return BuyerPriceMath.NormalizePercent(_pricing.Percent);
        }

        private async Task NotifyDeclineAsync(Graph graph, BuyerProjectBid bid, CancellationToken cancellationToken)
        {
            await NotifyAsync(graph.Project.OwnerIdentityId, "project.bid_declined", new
            {
                projectId = graph.Project.PublicId,
                bidId = bid.PublicId,
                scope = bid.Scope,
                amount = bid.BuyerAmount,
                currency = bid.Currency,
                leadTimeDays = bid.LeadDays,
                estimatedShipping = bid.EstimatedShipping,
                supplierLabel = ProjectSupplierLabels.For(bid.WorkshopId, WorkshopIds(graph)),
                reason = bid.DeclineReason
            }, cancellationToken);
            if (_notifier == null)
            {
                return;
            }

            var workshop = await _db.Set<Workshop>().Include(row => row.UserAccount).ThenInclude(row => row.Identity)
                .FirstOrDefaultAsync(row => row.Id == bid.WorkshopId, cancellationToken);
            var identityId = workshop?.UserAccount?.Identity?.Id;
            if (identityId == null || identityId == graph.Project.OwnerIdentityId)
            {
                return;
            }

            await _notifier.PublishAsync(identityId.Value, "project.bid_declined", new
            {
                projectId = graph.Project.PublicId,
                bidId = bid.PublicId,
                scope = bid.Scope,
                amount = bid.Amount,
                currency = bid.Currency,
                leadTimeDays = bid.LeadDays,
                estimatedShipping = bid.EstimatedShipping,
                reason = bid.DeclineReason
            }, cancellationToken);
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

        private static BuyerProjectResult Problem(int statusCode, string message)
        {
            return new BuyerProjectResult { StatusCode = statusCode, Message = message };
        }

        private static BuyerProjectResult Missing()
        {
            return new BuyerProjectResult { StatusCode = 404 };
        }

        private enum Audience
        {
            Buyer,
            Shop,
            Admin
        }

        private sealed class ShopFace
        {
            public string Name { get; init; } = "";
            public string? City { get; init; }
            public string? State { get; init; }
        }

        private sealed class Graph
        {
            public required BuyerProject Project { get; init; }
            public List<BuyerProjectLot> Memberships { get; init; } = [];
            public List<BidLotPart> Parts { get; init; } = [];
            public List<BuyerProjectBid> Bids { get; init; } = [];
            public List<BuyerProjectPartState> States { get; init; } = [];
            public List<BuyerProjectPartEvent> Events { get; init; } = [];
            public List<BuyerProjectAward> Awards { get; init; } = [];
            public Dictionary<int, ShopFace> Shops { get; init; } = [];
        }
    }
}
