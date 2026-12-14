namespace Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices
{
    public sealed class ProjectInvoiceLine
    {
        public string Description { get; init; } = "";
        public long AmountMinor { get; init; }
    }

    public sealed class ProjectInvoiceDraftRequest
    {
        public string CustomerId { get; init; } = "";
        public string Description { get; init; } = "";
        /// <summary>Sum of <see cref="Lines"/> in minor units. Part prices and shipping are separate lines.</summary>
        public long AmountMinor { get; init; }
        public IReadOnlyList<ProjectInvoiceLine> Lines { get; init; } = [];
        public string Currency { get; init; } = "usd";
        public string ProjectOrderId { get; init; } = "";
        public string Reference { get; init; } = "";
        public int DaysUntilDue { get; init; } = 14;
        public IReadOnlyList<string> PaymentMethodTypes { get; init; } = ["card"];
    }

    public sealed class ProjectInvoiceDraft
    {
        public string InvoiceId { get; init; } = "";
        public string Status { get; init; } = "draft";
        public string? HostedInvoiceUrl { get; init; }
        public bool Sent { get; init; }
        public string Description { get; init; } = "";
        public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();
    }

    /// <summary>Draft and send project invoices. Instant-quote PaymentIntents are not used here.</summary>
    public interface IProjectBuyerCustomer
    {
        Task<string> GetOrCreateAsync(int identityId, string? email, string? name, CancellationToken cancellationToken);
    }

    public interface IProjectInvoiceClient
    {
        bool IsConfigured { get; }
        Task<ProjectInvoiceDraft> CreateDraftAsync(ProjectInvoiceDraftRequest request, CancellationToken cancellationToken);
        Task<ProjectInvoiceDraft> FinalizeAndSendAsync(string invoiceId, int daysUntilDue, IReadOnlyList<string> paymentMethodTypes, CancellationToken cancellationToken);
        Task MarkPaidOutOfBandAsync(string invoiceId, CancellationToken cancellationToken);
    }
}
