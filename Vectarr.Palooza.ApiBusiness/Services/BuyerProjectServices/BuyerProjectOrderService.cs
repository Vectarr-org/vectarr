using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.ApiBusiness.Services.BillingServices;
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
    /// Project orders are separate from instant-quote checkout. Award creates an awaiting-payment
    /// record. A draft invoice is created only when an admin asks, and it is not sent until finalize.
    /// </summary>
    public sealed class BuyerProjectOrderService
    {
        public const string InvoicePaid = "invoice.paid";
        public const string InvoicePaymentFailed = "invoice.payment_failed";
        public const string InvoiceVoided = "invoice.voided";

        private readonly VectarrPostgresDBContext _db;
        private readonly ProjectOrderOptions _options;
        private readonly IBidLotNotifier? _notifier;
        private readonly IProjectInvoiceClient? _invoices;
        private readonly IProjectBuyerCustomer? _customers;
        private readonly StripeGateway? _stripe;

        public BuyerProjectOrderService(
            VectarrPostgresDBContext db,
            ProjectOrderOptions? options = null,
            IBidLotNotifier? notifier = null,
            IProjectInvoiceClient? invoices = null,
            IProjectBuyerCustomer? customers = null,
            StripeGateway? stripe = null)
        {
            _db = db;
            _options = options ?? new ProjectOrderOptions();
            _notifier = notifier;
            _invoices = invoices;
            _customers = customers;
            _stripe = stripe;
        }

        public static string InvoiceDescription(string referenceNumber) => "Vectarr project " + referenceNumber;

        public async Task<string?> AwardBlockedReasonAsync(int projectId, CancellationToken cancellationToken)
        {
            var order = await _db.BuyerProjectOrders.FirstOrDefaultAsync(row => row.BuyerProjectId == projectId && !row.IsRemoved, cancellationToken);
            if (order == null || order.PaymentStatus == ProjectPaymentStatus.AwaitingPayment && string.IsNullOrEmpty(order.StripeInvoiceId))
            {
                return null;
            }

            if (order.PaymentStatus != ProjectPaymentStatus.AwaitingPayment)
            {
                return "This order is no longer awaiting payment.";
            }

            return "Void the invoice before awarding more work.";
        }

        public async Task SyncAwaitingPaymentAsync(int projectId, CancellationToken cancellationToken)
        {
            var project = await _db.BuyerProjects.FirstAsync(row => row.Id == projectId, cancellationToken);
            var awarded = await LoadAwardedAsync(project.Id, cancellationToken);
            var existing = await _db.BuyerProjectOrders
                .Include(row => row.Lines).ThenInclude(row => row.Parts)
                .FirstOrDefaultAsync(row => row.BuyerProjectId == project.Id && !row.IsRemoved, cancellationToken);
            if (existing != null && (existing.PaymentStatus != ProjectPaymentStatus.AwaitingPayment || !string.IsNullOrEmpty(existing.StripeInvoiceId)))
            {
                return;
            }

            var order = existing ?? NewOrder(project);
            await FillLinesAsync(project, order, awarded, cancellationToken);
            if (existing == null)
            {
                project.Orders.Add(order);
            }

            project.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<BuyerProjectOrderResult> CreateAsync(int ownerIdentityId, Guid projectId, CancellationToken cancellationToken)
        {
            if (!_options.Enabled)
            {
                return Disabled();
            }

            var project = await OwnedProject(ownerIdentityId, projectId, cancellationToken);
            if (project == null)
            {
                return Missing();
            }

            var awarded = await LoadAwardedAsync(project.Id, cancellationToken);
            if (awarded.Count == 0)
            {
                return Problem(400, "Award at least one bid before creating an order.");
            }

            var existing = await OrderQuery().FirstOrDefaultAsync(row => row.BuyerProjectId == project.Id, cancellationToken);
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

            var order = NewOrder(project);
            await FillLinesAsync(project, order, awarded, cancellationToken);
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

            var project = await OwnedProject(ownerIdentityId, projectId, cancellationToken);
            if (project == null)
            {
                return Missing();
            }

            var query = OrderQuery().Where(row => row.BuyerProjectId == project.Id);
            var order = orderId.HasValue
                ? await query.FirstOrDefaultAsync(row => row.PublicId == orderId.Value, cancellationToken)
                : await query.OrderByDescending(row => row.CreatedDate).FirstOrDefaultAsync(cancellationToken);
            if (order == null)
            {
                return Problem(404, "No project order exists.");
            }

            return new BuyerProjectOrderResult { Order = Map(order, replayed: false) };
        }

        /// <summary>Returns the payable. Does not charge a card, send an invoice, or tell a shop to start.</summary>
        public async Task<BuyerProjectOrderResult> ChargeAsync(int ownerIdentityId, Guid projectId, Guid orderId, CancellationToken cancellationToken)
        {
            if (!_options.Enabled)
            {
                return Disabled();
            }

            var project = await OwnedProject(ownerIdentityId, projectId, cancellationToken);
            if (project == null)
            {
                return Missing();
            }

            var order = await OrderQuery().FirstOrDefaultAsync(row => row.PublicId == orderId && row.BuyerProjectId == project.Id, cancellationToken);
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

        public async Task<BuyerProjectOrderResult> CreateDraftInvoiceAsync(bool isAdmin, Guid projectId, Guid orderId, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Problem(403, "This action requires a Vectarr admin account.");
            }

            if (_invoices == null || !_invoices.IsConfigured || _customers == null)
            {
                return Problem(400, ProjectOrderCharge.PaymentsNotConfigured);
            }

            var loaded = await AdminOrder(projectId, orderId, cancellationToken);
            if (loaded.Error != null)
            {
                return loaded.Error;
            }

            var order = loaded.Order!;
            var project = loaded.Project!;
            if (!string.IsNullOrEmpty(order.StripeInvoiceId))
            {
                return new BuyerProjectOrderResult { Order = Map(order, replayed: true) };
            }

            if (order.PaymentStatus != ProjectPaymentStatus.AwaitingPayment)
            {
                return Problem(400, "An invoice can be created only while the order is awaiting payment.");
            }

            var buyer = await _db.Set<Identity>().FirstAsync(row => row.Id == project.OwnerIdentityId, cancellationToken);
            var name = string.Join(" ", new[] { buyer.FirstName, buyer.LastName }.Where(value => !string.IsNullOrWhiteSpace(value))).Trim();
            var customerId = await _customers.GetOrCreateAsync(buyer.Id, buyer.EmailAddress, name, cancellationToken);
            var days = _stripe == null || _stripe.GetConfig().InvoiceDaysUntilDue < 1 ? 14 : _stripe.GetConfig().InvoiceDaysUntilDue;
            var methods = _stripe?.GetConfig().InvoicePaymentMethodTypes ?? ["card", "us_bank_transfer"];
            ApplyDue(order);
            var description = InvoiceDescription(project.ReferenceNumber);
            var invoiceLines = InvoiceLines(order, project.ReferenceNumber);
            var draft = await _invoices.CreateDraftAsync(new ProjectInvoiceDraftRequest
            {
                CustomerId = customerId,
                Description = description,
                AmountMinor = StripeGateway.ToMinorUnits(order.AmountDue),
                Lines = invoiceLines,
                Currency = order.Currency,
                ProjectOrderId = order.PublicId.ToString("D"),
                Reference = project.ReferenceNumber,
                DaysUntilDue = days,
                PaymentMethodTypes = methods
            }, cancellationToken);
            order.StripeInvoiceId = draft.InvoiceId;
            order.StripeInvoiceStatus = string.IsNullOrWhiteSpace(draft.Status) ? "draft" : draft.Status;
            order.HostedInvoiceUrl = null;
            order.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return new BuyerProjectOrderResult { Order = Map(order, replayed: false) };
        }

        public async Task<BuyerProjectOrderResult> FinalizeInvoiceAsync(bool isAdmin, Guid projectId, Guid orderId, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Problem(403, "This action requires a Vectarr admin account.");
            }

            if (_invoices == null || !_invoices.IsConfigured)
            {
                return Problem(400, ProjectOrderCharge.PaymentsNotConfigured);
            }

            var loaded = await AdminOrder(projectId, orderId, cancellationToken);
            if (loaded.Error != null)
            {
                return loaded.Error;
            }

            var order = loaded.Order!;
            if (string.IsNullOrEmpty(order.StripeInvoiceId))
            {
                return Problem(400, "Create the draft invoice before sending it.");
            }

            if (!string.IsNullOrEmpty(order.HostedInvoiceUrl))
            {
                return new BuyerProjectOrderResult { Order = Map(order, replayed: true) };
            }

            var days = _stripe == null || _stripe.GetConfig().InvoiceDaysUntilDue < 1 ? 14 : _stripe.GetConfig().InvoiceDaysUntilDue;
            var methods = _stripe?.GetConfig().InvoicePaymentMethodTypes ?? ["card", "us_bank_transfer"];
            var sent = await _invoices.FinalizeAndSendAsync(order.StripeInvoiceId, days, methods, cancellationToken);
            order.StripeInvoiceStatus = string.IsNullOrWhiteSpace(sent.Status) ? "open" : sent.Status;
            order.HostedInvoiceUrl = sent.HostedInvoiceUrl;
            order.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return new BuyerProjectOrderResult { Order = Map(order, replayed: false) };
        }

        public async Task<BuyerProjectOrderResult> MarkPaidAsync(int actorIdentityId, bool isAdmin, Guid projectId, Guid orderId, BuyerProjectMarkPaidRequest request, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Problem(403, "This action requires a Vectarr admin account.");
            }

            var loaded = await AdminOrder(projectId, orderId, cancellationToken);
            if (loaded.Error != null)
            {
                return loaded.Error;
            }

            var order = loaded.Order!;
            if (order.PaymentStatus == ProjectPaymentStatus.Paid || order.PaymentStatus == ProjectPaymentStatus.InProduction || order.PaymentStatus == ProjectPaymentStatus.Shipped)
            {
                return new BuyerProjectOrderResult { Order = Map(order, replayed: true) };
            }

            if (order.PaymentStatus != ProjectPaymentStatus.AwaitingPayment)
            {
                return Problem(400, "Only an order awaiting payment can be marked paid.");
            }

            var method = (request.Method ?? "").Trim();
            var reference = (request.Reference ?? "").Trim();
            if (method.Length is < 1 or > 40 || reference.Length is < 1 or > 120)
            {
                return Problem(400, "Method and reference are required.");
            }

            ApplyDue(order);
            if (request.Amount == null || request.Amount != order.AmountDue)
            {
                return Problem(400, "Amount must equal the amount due.");
            }

            if (!string.IsNullOrEmpty(order.StripeInvoiceId))
            {
                if (_invoices == null || !_invoices.IsConfigured)
                {
                    return Problem(400, ProjectOrderCharge.PaymentsNotConfigured);
                }

                await _invoices.MarkPaidOutOfBandAsync(order.StripeInvoiceId, cancellationToken);
            }

            await EnterPaidAsync(order, loaded.Project!, method, reference, request.Amount.Value, actorIdentityId, cancellationToken);
            return new BuyerProjectOrderResult { Order = Map(order, replayed: false) };
        }

        public async Task<BuyerProjectOrderResult> SetProgressStatusAsync(bool isAdmin, Guid projectId, Guid orderId, string? status, CancellationToken cancellationToken)
        {
            if (!isAdmin)
            {
                return Problem(403, "This action requires a Vectarr admin account.");
            }

            var loaded = await AdminOrder(projectId, orderId, cancellationToken);
            if (loaded.Error != null)
            {
                return loaded.Error;
            }

            var next = (status ?? "").Trim();
            var order = loaded.Order!;
            var allowed = next switch
            {
                ProjectPaymentStatus.InProduction => order.PaymentStatus == ProjectPaymentStatus.Paid,
                ProjectPaymentStatus.Shipped => order.PaymentStatus == ProjectPaymentStatus.InProduction,
                ProjectPaymentStatus.Cancelled => order.PaymentStatus is ProjectPaymentStatus.AwaitingPayment or ProjectPaymentStatus.Paid,
                _ => false
            };
            if (!allowed)
            {
                return Problem(400, "That status is not the next step for this order.");
            }

            order.PaymentStatus = next;
            order.Status = next;
            order.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return new BuyerProjectOrderResult { Order = Map(order, replayed: false) };
        }

        public async Task ApplyInvoiceEventAsync(string eventId, string eventType, string? projectOrderId, string? reference, long? amountPaidMinor, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(eventId))
            {
                return;
            }

            if (await _db.ProcessedStripeEvents.AnyAsync(row => row.EventId == eventId, cancellationToken))
            {
                return;
            }

            _db.ProcessedStripeEvents.Add(new ProcessedStripeEvent { EventId = eventId, EventType = eventType });
            if (!Guid.TryParse(projectOrderId, out var orderId))
            {
                await _db.SaveChangesAsync(cancellationToken);
                return;
            }

            var order = await OrderQuery().FirstOrDefaultAsync(row => row.PublicId == orderId, cancellationToken);
            var project = order == null ? null : await _db.BuyerProjects.FirstOrDefaultAsync(row => row.Id == order.BuyerProjectId, cancellationToken);
            var matches = order != null && project != null
                && string.Equals(project.ReferenceNumber, reference, StringComparison.Ordinal);
            if (!matches)
            {
                await _db.SaveChangesAsync(cancellationToken);
                return;
            }

            if (eventType == InvoicePaid && order!.PaymentStatus == ProjectPaymentStatus.AwaitingPayment)
            {
                ApplyDue(order);
                var dueMinor = StripeGateway.ToMinorUnits(order.AmountDue);
                if (amountPaidMinor.HasValue && amountPaidMinor.Value != dueMinor)
                {
                    order.PaymentFailureNote = "The invoice payment did not match the amount due.";
                    order.LastModified = DateTime.UtcNow;
                    await _db.SaveChangesAsync(cancellationToken);
                    return;
                }

                var amount = amountPaidMinor.HasValue ? StripeGateway.FromMinorUnits(amountPaidMinor.Value) : order.AmountDue;
                await EnterPaidAsync(order, project!, "stripe", order.StripeInvoiceId ?? eventId, amount, null, cancellationToken);
                return;
            }

            if (eventType == InvoicePaymentFailed && order!.PaymentStatus == ProjectPaymentStatus.AwaitingPayment)
            {
                order.PaymentFailureNote = "The invoice payment failed.";
                order.LastModified = DateTime.UtcNow;
            }
            else if (eventType == InvoiceVoided && order!.PaymentStatus is ProjectPaymentStatus.AwaitingPayment or ProjectPaymentStatus.Paid)
            {
                order.PaymentStatus = ProjectPaymentStatus.Cancelled;
                order.Status = ProjectPaymentStatus.Cancelled;
                order.StripeInvoiceStatus = "void";
                order.LastModified = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task EnterPaidAsync(BuyerProjectOrder order, BuyerProject project, string method, string reference, decimal amount, int? actorIdentityId, CancellationToken cancellationToken)
        {
            var firstTime = order.StartNoticeSentAt == null && order.PaymentStatus != ProjectPaymentStatus.Paid;
            order.PaymentStatus = ProjectPaymentStatus.Paid;
            order.Status = ProjectPaymentStatus.Paid;
            order.PaymentMethod = method;
            order.PaymentReference = reference;
            order.PaymentAmount = amount;
            order.PaidByIdentityId = actorIdentityId;
            order.PaidAt = DateTime.UtcNow;
            order.ChargeStatus = ProjectOrderCharge.NotCharged;
            order.LastModified = DateTime.UtcNow;
            if (firstTime)
            {
                order.StartNoticeSentAt = order.PaidAt;
                await NotifyShopsAsync(project, order, cancellationToken);
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task NotifyShopsAsync(BuyerProject project, BuyerProjectOrder order, CancellationToken cancellationToken)
        {
            if (_notifier == null)
            {
                return;
            }

            var bidIds = order.Lines.Select(row => row.BuyerProjectBidId).ToList();
            var bids = await _db.BuyerProjectBids.Where(row => bidIds.Contains(row.Id)).ToListAsync(cancellationToken);
            foreach (var line in order.Lines)
            {
                var bid = bids.FirstOrDefault(row => row.Id == line.BuyerProjectBidId);
                if (bid == null)
                {
                    continue;
                }

                var workshop = await _db.Set<Workshop>().Include(row => row.UserAccount).ThenInclude(row => row.Identity)
                    .FirstOrDefaultAsync(row => row.Id == bid.WorkshopId, cancellationToken);
                var identityId = workshop?.UserAccount?.Identity?.Id;
                if (identityId == null || identityId == project.OwnerIdentityId)
                {
                    continue;
                }

                await _notifier.PublishAsync(identityId.Value, ProjectPaymentStatus.StartEvent, new
                {
                    projectId = project.PublicId,
                    orderId = order.PublicId,
                    bidId = line.BidPublicId,
                    scope = line.Scope,
                    amount = line.ShopAmount,
                    currency = order.Currency,
                    leadTimeDays = line.LeadDays,
                    estimatedShipping = line.EstimatedShipping
                }, cancellationToken);
            }
        }

        private async Task FillLinesAsync(BuyerProject project, BuyerProjectOrder order, List<BuyerProjectBid> awarded, CancellationToken cancellationToken)
        {
            if (order.Id != 0 && order.Lines.Count > 0)
            {
                _db.RemoveRange(order.Lines.SelectMany(row => row.Parts));
                _db.RemoveRange(order.Lines);
                order.Lines.Clear();
            }

            var workshopIds = await _db.BuyerProjectBids
                .Where(row => row.BuyerProjectId == project.Id && !row.IsRemoved)
                .Select(row => row.WorkshopId)
                .ToListAsync(cancellationToken);
            var partIds = awarded.SelectMany(row => row.CoveredParts).Select(row => row.BidLotPartId).Distinct().ToList();
            var parts = await _db.BidLotParts.Where(part => partIds.Contains(part.Id)).ToListAsync(cancellationToken);
            var partById = parts.ToDictionary(part => part.Id);
            foreach (var bid in awarded.OrderBy(row => ScopeRank(row.Scope)).ThenBy(row => row.PublicId))
            {
                var line = new BuyerProjectOrderLine
                {
                    BuyerProjectBidId = bid.Id,
                    BidPublicId = bid.PublicId,
                    Scope = bid.Scope,
                    SupplierLabel = ProjectSupplierLabels.For(bid.WorkshopId, workshopIds),
                    ShopAmount = bid.Amount,
                    MarkupPercent = bid.MarkupPercent,
                    BuyerAmount = bid.BuyerAmount,
                    Amount = bid.BuyerAmount,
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

            ApplyDue(order);
            order.Currency = project.Currency;
            order.Status = ProjectPaymentStatus.AwaitingPayment;
            order.PaymentStatus = ProjectPaymentStatus.AwaitingPayment;
        }

        private static BuyerProjectOrder NewOrder(BuyerProject project)
        {
            return new BuyerProjectOrder
            {
                PublicId = Guid.NewGuid(),
                Status = ProjectPaymentStatus.AwaitingPayment,
                PaymentStatus = ProjectPaymentStatus.AwaitingPayment,
                ChargeStatus = ProjectOrderCharge.NotCharged,
                ChargeMessage = ProjectOrderCharge.NotChargedMessage,
                Currency = project.Currency
            };
        }

        private async Task<List<BuyerProjectBid>> LoadAwardedAsync(int projectId, CancellationToken cancellationToken)
        {
            return await _db.BuyerProjectBids
                .Include(row => row.CoveredParts)
                .Where(row => row.BuyerProjectId == projectId && !row.IsRemoved && row.Status == BuyerProjectBidStatuses.Awarded)
                .ToListAsync(cancellationToken);
        }

        private IQueryable<BuyerProjectOrder> OrderQuery()
        {
            return _db.BuyerProjectOrders.Include(row => row.Lines).ThenInclude(row => row.Parts).Where(row => !row.IsRemoved);
        }

        private async Task<BuyerProject?> OwnedProject(int ownerIdentityId, Guid projectId, CancellationToken cancellationToken)
        {
            var project = await _db.BuyerProjects.FirstOrDefaultAsync(row => row.PublicId == projectId && !row.IsRemoved, cancellationToken);
            return project == null || project.OwnerIdentityId != ownerIdentityId ? null : project;
        }

        private async Task<(BuyerProject? Project, BuyerProjectOrder? Order, BuyerProjectOrderResult? Error)> AdminOrder(Guid projectId, Guid orderId, CancellationToken cancellationToken)
        {
            var project = await _db.BuyerProjects.FirstOrDefaultAsync(row => row.PublicId == projectId && !row.IsRemoved, cancellationToken);
            if (project == null)
            {
                return (null, null, Missing());
            }

            var order = await OrderQuery().FirstOrDefaultAsync(row => row.PublicId == orderId && row.BuyerProjectId == project.Id, cancellationToken);
            return order == null ? (project, null, Missing()) : (project, order, null);
        }

        private static void ApplyDue(BuyerProjectOrder order)
        {
            var due = BuyerOrderTotal.Sum(ActiveLines(order).Select(row => (row.BuyerAmount, row.EstimatedShipping)));
            order.AmountDue = due;
            order.Total = due;
        }

        private static IEnumerable<BuyerProjectOrderLine> ActiveLines(BuyerProjectOrder order)
        {
            return order.Lines.Where(row => !row.IsRemoved);
        }

        /// <summary>
        /// One part line at the buyer price, then one shipping line at cost.
        /// A missing quote is a zero line labeled as not included. Shop names and the markup are not used.
        /// </summary>
        public static IReadOnlyList<ProjectInvoiceLine> InvoiceLines(BuyerProjectOrder order, string reference)
        {
            var lines = new List<ProjectInvoiceLine>();
            foreach (var line in ActiveLines(order).OrderBy(row => ScopeRank(row.Scope)).ThenBy(row => row.BidPublicId))
            {
                lines.Add(new ProjectInvoiceLine
                {
                    Description = InvoiceDescription(reference) + " " + line.Scope,
                    AmountMinor = StripeGateway.ToMinorUnits(line.BuyerAmount)
                });
                var quoted = line.EstimatedShipping;
                lines.Add(new ProjectInvoiceLine
                {
                    Description = quoted.HasValue ? "Shipping" : BuyerOrderTotal.ShippingNotIncluded,
                    AmountMinor = StripeGateway.ToMinorUnits(BuyerOrderTotal.Charge(quoted))
                });
            }

            return lines;
        }

        private static BuyerProjectOrderModel Map(BuyerProjectOrder order, bool replayed)
        {
            var lines = ActiveLines(order).ToList();
            var partTotal = lines.Sum(row => row.BuyerAmount);
            var quotedShipping = ProjectShippingEstimate.Sum(lines.Select(row => row.EstimatedShipping));
            var chargedShipping = lines.Sum(row => BuyerOrderTotal.Charge(row.EstimatedShipping));
            var due = partTotal + chargedShipping;
            return new BuyerProjectOrderModel
            {
                Id = order.PublicId,
                Status = order.Status,
                PaymentStatus = order.PaymentStatus,
                PaymentMethod = order.PaymentMethod,
                PaymentReference = order.PaymentReference,
                PaymentAmount = order.PaymentAmount,
                PaidAt = order.PaidAt,
                ChargeStatus = order.ChargeStatus,
                ChargeMessage = order.ChargeMessage,
                Currency = order.Currency,
                AmountDue = due,
                HostedInvoiceUrl = order.HostedInvoiceUrl,
                Total = due,
                Shipping = chargedShipping,
                ShippingNote = BuyerOrderTotal.NoteFor(lines.Select(row => row.EstimatedShipping)),
                EstimatedShipping = quotedShipping,
                EstimatedAllIn = ProjectShippingEstimate.AllIn(partTotal, quotedShipping),
                EstimatedAllInLabel = ProjectShippingEstimate.AllInLabel,
                Replayed = replayed,
                CreatedAt = order.CreatedDate.Kind == DateTimeKind.Utc ? order.CreatedDate : DateTime.SpecifyKind(order.CreatedDate, DateTimeKind.Utc),
                Lines = lines
                    .OrderBy(row => ScopeRank(row.Scope))
                    .ThenBy(row => row.BidPublicId)
                    .Select(row => new BuyerProjectOrderLineModel
                    {
                        BidId = row.BidPublicId,
                        Scope = row.Scope,
                        SupplierLabel = row.SupplierLabel,
                        Amount = row.BuyerAmount,
                        EstimatedShipping = row.EstimatedShipping,
                        ShippingNote = BuyerOrderTotal.Note(row.EstimatedShipping),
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
