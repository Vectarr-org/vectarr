using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices
{
    public sealed class BuyerProjectOrderResult
    {
        public int StatusCode { get; init; } = 200;
        public string? Message { get; init; }
        public BuyerProjectOrderModel? Order { get; init; }
    }

    /// <summary>
    /// Separate from instant-quote checkout. When the flag is off this writes nothing.
    /// The charge method does not call a payment provider.
    /// </summary>
    public sealed class BuyerProjectOrderService
    {
        private readonly VectarrPostgresDBContext _db;
        private readonly ProjectOrderOptions _options;

        public BuyerProjectOrderService(VectarrPostgresDBContext db, ProjectOrderOptions? options = null)
        {
            _db = db;
            _options = options ?? new ProjectOrderOptions();
        }

        public async Task<BuyerProjectOrderResult> CreateAsync(int ownerIdentityId, Guid projectId, CancellationToken cancellationToken)
        {
            if (!_options.Enabled)
            {
                return Disabled();
            }

            var project = await _db.BuyerProjects.FirstOrDefaultAsync(row => row.PublicId == projectId && !row.IsRemoved, cancellationToken);
            if (project == null || project.OwnerIdentityId != ownerIdentityId)
            {
                return Missing();
            }

            var awarded = await _db.BuyerProjectBids
                .Include(row => row.CoveredParts)
                .Where(row => row.BuyerProjectId == project.Id && !row.IsRemoved && row.Status == BuyerProjectBidStatuses.Awarded)
                .ToListAsync(cancellationToken);
            if (awarded.Count == 0)
            {
                return Problem(400, "Award at least one bid before creating an order.");
            }

            var existing = await _db.BuyerProjectOrders
                .Include(row => row.Lines).ThenInclude(row => row.Parts)
                .FirstOrDefaultAsync(row => row.BuyerProjectId == project.Id && !row.IsRemoved, cancellationToken);
            var awardedIds = awarded.Select(row => row.PublicId).OrderBy(id => id).ToList();
            if (existing != null)
            {
                var lined = existing.Lines.Select(row => row.BidPublicId).OrderBy(id => id).ToList();
                if (lined.SequenceEqual(awardedIds))
                {
                    return new BuyerProjectOrderResult { Order = Map(existing, replayed: true) };
                }

                return Problem(409, "An order already exists. Additional awards are not added to it.");
            }

            var workshopIds = await _db.BuyerProjectBids
                .Where(row => row.BuyerProjectId == project.Id && !row.IsRemoved)
                .Select(row => row.WorkshopId)
                .ToListAsync(cancellationToken);
            var shops = await _db.Set<Workshop>().Include(row => row.Address)
                .Where(row => awarded.Select(bid => bid.WorkshopId).Contains(row.Id))
                .ToListAsync(cancellationToken);
            var partIds = awarded.SelectMany(row => row.CoveredParts).Select(row => row.BidLotPartId).Distinct().ToList();
            var parts = await _db.BidLotParts.Where(part => partIds.Contains(part.Id)).ToListAsync(cancellationToken);
            var partById = parts.ToDictionary(part => part.Id);

            var order = new BuyerProjectOrder
            {
                PublicId = Guid.NewGuid(),
                Status = ProjectOrderCharge.PaymentPending,
                ChargeStatus = ProjectOrderCharge.NotCharged,
                ChargeMessage = ProjectOrderCharge.NotChargedMessage,
                Currency = project.Currency,
                // Price only. EstimatedShipping is stored on each line and is not part of this total.
                Total = awarded.Sum(row => row.Amount)
            };
            foreach (var bid in awarded.OrderBy(row => ScopeRank(row.Scope)).ThenBy(row => row.PublicId))
            {
                var shop = shops.FirstOrDefault(row => row.Id == bid.WorkshopId);
                var line = new BuyerProjectOrderLine
                {
                    BuyerProjectBidId = bid.Id,
                    BidPublicId = bid.PublicId,
                    Scope = bid.Scope,
                    SupplierLabel = ProjectSupplierLabels.For(bid.WorkshopId, workshopIds),
                    SupplierName = string.IsNullOrWhiteSpace(shop?.Name) ? "Shop" : shop!.Name!.Trim(),
                    SupplierCity = shop?.Address?.City,
                    SupplierState = shop?.Address?.State,
                    Amount = bid.Amount,
                    EstimatedShipping = bid.EstimatedShipping,
                    LeadDays = bid.LeadDays
                };
                foreach (var covered in bid.CoveredParts.Where(row => partById.ContainsKey(row.BidLotPartId)))
                {
                    var part = partById[covered.BidLotPartId];
                    line.Parts.Add(new BuyerProjectOrderLinePart
                    {
                        PartPublicId = part.PublicId,
                        PartNumber = part.PartNumber,
                        Quantity = part.Quantity
                    });
                }

                order.Lines.Add(line);
            }

            project.Orders.Add(order);
            project.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return new BuyerProjectOrderResult { StatusCode = 201, Order = Map(order, replayed: false) };
        }

        public async Task<BuyerProjectOrderResult> GetAsync(int ownerIdentityId, Guid projectId, Guid? orderId, CancellationToken cancellationToken)
        {
            if (!_options.Enabled)
            {
                return Disabled();
            }

            var project = await _db.BuyerProjects.FirstOrDefaultAsync(row => row.PublicId == projectId && !row.IsRemoved, cancellationToken);
            if (project == null || project.OwnerIdentityId != ownerIdentityId)
            {
                return Missing();
            }

            var query = _db.BuyerProjectOrders
                .Include(row => row.Lines).ThenInclude(row => row.Parts)
                .Where(row => row.BuyerProjectId == project.Id && !row.IsRemoved);
            var order = orderId.HasValue
                ? await query.FirstOrDefaultAsync(row => row.PublicId == orderId.Value, cancellationToken)
                : await query.OrderByDescending(row => row.CreatedDate).FirstOrDefaultAsync(cancellationToken);
            if (order == null)
            {
                return Problem(404, "No project order exists.");
            }

            return new BuyerProjectOrderResult { Order = Map(order, replayed: false) };
        }

        public async Task<BuyerProjectOrderResult> ChargeAsync(int ownerIdentityId, Guid projectId, Guid orderId, CancellationToken cancellationToken)
        {
            if (!_options.Enabled)
            {
                return Disabled();
            }

            var project = await _db.BuyerProjects.FirstOrDefaultAsync(row => row.PublicId == projectId && !row.IsRemoved, cancellationToken);
            if (project == null || project.OwnerIdentityId != ownerIdentityId)
            {
                return Missing();
            }

            var order = await _db.BuyerProjectOrders
                .Include(row => row.Lines).ThenInclude(row => row.Parts)
                .FirstOrDefaultAsync(row => row.PublicId == orderId && row.BuyerProjectId == project.Id && !row.IsRemoved, cancellationToken);
            if (order == null)
            {
                return Missing();
            }

            order.ChargeStatus = ProjectOrderCharge.NotCharged;
            order.ChargeMessage = ProjectOrderCharge.NotChargedMessage;
            order.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return new BuyerProjectOrderResult { Order = Map(order, replayed: false) };
        }

        private static BuyerProjectOrderModel Map(BuyerProjectOrder order, bool replayed)
        {
            var shipping = ProjectShippingEstimate.Sum(order.Lines.Select(row => row.EstimatedShipping));
            return new BuyerProjectOrderModel
            {
                Id = order.PublicId,
                Status = order.Status,
                ChargeStatus = order.ChargeStatus,
                ChargeMessage = order.ChargeMessage,
                Currency = order.Currency,
                Total = order.Total,
                EstimatedShipping = shipping,
                EstimatedAllIn = ProjectShippingEstimate.AllIn(order.Total, shipping),
                EstimatedAllInLabel = ProjectShippingEstimate.AllInLabel,
                Replayed = replayed,
                CreatedAt = order.CreatedDate.Kind == DateTimeKind.Utc ? order.CreatedDate : DateTime.SpecifyKind(order.CreatedDate, DateTimeKind.Utc),
                Lines = order.Lines
                    .OrderBy(row => ScopeRank(row.Scope))
                    .ThenBy(row => row.BidPublicId)
                    .Select(row => new BuyerProjectOrderLineModel
                    {
                        BidId = row.BidPublicId,
                        Scope = row.Scope,
                        SupplierLabel = row.SupplierLabel,
                        AwardedSupplier = new AwardedSupplierModel
                        {
                            Name = row.SupplierName ?? "Shop",
                            City = row.SupplierCity,
                            State = row.SupplierState
                        },
                        Amount = row.Amount,
                        EstimatedShipping = row.EstimatedShipping,
                        LeadDays = row.LeadDays,
                        Parts = row.Parts
                            .OrderBy(part => part.PartNumber)
                            .Select(part => new BuyerProjectOrderPartModel
                            {
                                Id = part.PartPublicId,
                                PartNumber = part.PartNumber,
                                Quantity = part.Quantity
                            })
                            .ToList()
                    })
                    .ToList()
            };
        }

        private static int ScopeRank(string scope)
        {
            return scope switch
            {
                BuyerProjectBidScopes.Package => 0,
                BuyerProjectBidScopes.Lot => 1,
                _ => 2
            };
        }

        private static BuyerProjectOrderResult Disabled()
        {
            return new BuyerProjectOrderResult { StatusCode = 404, Message = ProjectOrderCharge.DisabledMessage };
        }

        private static BuyerProjectOrderResult Missing()
        {
            return new BuyerProjectOrderResult { StatusCode = 404 };
        }

        private static BuyerProjectOrderResult Problem(int statusCode, string message)
        {
            return new BuyerProjectOrderResult { StatusCode = statusCode, Message = message };
        }
    }
}
