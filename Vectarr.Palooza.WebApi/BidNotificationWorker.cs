using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;

namespace Vectarr.Palooza.WebApi
{
    /// <summary>
    /// Sends due webhook deliveries and emits lot.deadline_passed once per lot.
    /// Failures are logged and do not stop the API.
    /// </summary>
    public sealed class BidNotificationWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<BidNotificationWorker> _logger;

        public BidNotificationWorker(IServiceScopeFactory scopes, ILogger<BidNotificationWorker> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var dispatcher = scope.ServiceProvider.GetRequiredService<WebhookDispatcher>();
                    await dispatcher.SweepDeadlinesAsync(stoppingToken);
                    await dispatcher.ProcessDueAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Bid notification sweep failed.");
                }

                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }
    }
}
