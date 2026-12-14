using Vectarr.Palooza.ApiBusiness.Services.BillingServices;

namespace Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices
{
    public sealed class StripeProjectBuyerCustomer : IProjectBuyerCustomer
    {
        private readonly StripeCustomerServices _customers;

        public StripeProjectBuyerCustomer(StripeCustomerServices customers)
        {
            _customers = customers;
        }

        public Task<string> GetOrCreateAsync(int identityId, string? email, string? name, CancellationToken cancellationToken)
        {
            return _customers.GetOrCreateCustomerId(identityId, email, name);
        }
    }

    /// <summary>
    /// Draft Stripe invoices for project orders. Instant-quote PaymentIntents are untouched.
    /// Stripe objects carry only the project order id and reference.
    /// </summary>
    public sealed class StripeProjectInvoiceClient : IProjectInvoiceClient
    {
        public const string OrderMetadataKey = "project_order_id";
        public const string ReferenceMetadataKey = "reference";

        private readonly StripeGateway _stripe;

        public StripeProjectInvoiceClient(StripeGateway stripe)
        {
            _stripe = stripe;
        }

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_stripe.GetConfig().SecretKey);

        public async Task<ProjectInvoiceDraft> CreateDraftAsync(ProjectInvoiceDraftRequest request, CancellationToken cancellationToken)
        {
            var client = _stripe.CreateClient();
            var metadata = Metadata(request.ProjectOrderId, request.Reference);
            var invoices = new Stripe.InvoiceService(client);
            var invoice = await invoices.CreateAsync(new Stripe.InvoiceCreateOptions
            {
                Customer = request.CustomerId,
                CollectionMethod = "send_invoice",
                DaysUntilDue = request.DaysUntilDue,
                AutoAdvance = false,
                Description = request.Description,
                Metadata = metadata,
                PendingInvoiceItemsBehavior = "exclude",
                Currency = request.Currency
            }, new Stripe.RequestOptions { IdempotencyKey = "vectarr-project-invoice-" + request.ProjectOrderId }, cancellationToken);

            var items = new Stripe.InvoiceItemService(client);
            var lines = request.Lines.Count == 0
                ? [new ProjectInvoiceLine { Description = request.Description, AmountMinor = request.AmountMinor }]
                : request.Lines;
            for (var index = 0; index < lines.Count; index++)
            {
                var line = lines[index];
                await items.CreateAsync(new Stripe.InvoiceItemCreateOptions
                {
                    Customer = request.CustomerId,
                    Invoice = invoice.Id,
                    Amount = line.AmountMinor,
                    Currency = request.Currency,
                    Description = line.Description,
                    Metadata = metadata
                }, new Stripe.RequestOptions { IdempotencyKey = "vectarr-project-invoice-item-" + request.ProjectOrderId + "-" + index }, cancellationToken);
            }

            return new ProjectInvoiceDraft
            {
                InvoiceId = invoice.Id,
                Status = invoice.Status ?? "draft",
                HostedInvoiceUrl = null,
                Sent = false,
                Description = request.Description,
                Metadata = metadata
            };
        }

        public async Task<ProjectInvoiceDraft> FinalizeAndSendAsync(string invoiceId, int daysUntilDue, IReadOnlyList<string> paymentMethodTypes, CancellationToken cancellationToken)
        {
            var invoices = new Stripe.InvoiceService(_stripe.CreateClient());
            var methods = paymentMethodTypes.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim()).Distinct(StringComparer.Ordinal).ToList();
            await invoices.UpdateAsync(invoiceId, new Stripe.InvoiceUpdateOptions
            {
                CollectionMethod = "send_invoice",
                DaysUntilDue = daysUntilDue,
                PaymentSettings = methods.Count == 0 ? null : new Stripe.InvoicePaymentSettingsOptions { PaymentMethodTypes = methods }
            }, cancellationToken: cancellationToken);
            await invoices.FinalizeInvoiceAsync(invoiceId, new Stripe.InvoiceFinalizeOptions { AutoAdvance = false }, cancellationToken: cancellationToken);
            var sent = await invoices.SendInvoiceAsync(invoiceId, cancellationToken: cancellationToken);
            return new ProjectInvoiceDraft
            {
                InvoiceId = sent.Id,
                Status = sent.Status ?? "open",
                HostedInvoiceUrl = sent.HostedInvoiceUrl,
                Sent = true,
                Description = sent.Description ?? "",
                Metadata = sent.Metadata ?? new Dictionary<string, string>()
            };
        }

        public Task MarkPaidOutOfBandAsync(string invoiceId, CancellationToken cancellationToken)
        {
            return new Stripe.InvoiceService(_stripe.CreateClient()).PayAsync(
                invoiceId,
                new Stripe.InvoicePayOptions { PaidOutOfBand = true },
                cancellationToken: cancellationToken);
        }

        public static Dictionary<string, string> Metadata(string projectOrderId, string reference)
        {
            return new Dictionary<string, string>
            {
                [OrderMetadataKey] = projectOrderId,
                [ReferenceMetadataKey] = reference
            };
        }
    }
}
