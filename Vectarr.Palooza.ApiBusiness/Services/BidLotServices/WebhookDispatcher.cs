using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Vectarr.Palooza.ApiBusiness.IServices;
using Vectarr.Palooza.Classes.Webhooks;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BidLotServices
{
    public interface IWebhookDns
    {
        Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken);
    }

    public interface IWebhookHttpSender
    {
        Task<(int StatusCode, string? Error)> SendAsync(Uri url, string body, IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken);
    }

    public interface IBidLotNotifier
    {
        Task PublishAsync(int ownerIdentityId, string eventType, object data, CancellationToken cancellationToken);
    }

    public sealed class WebhookDispatcher : IBidLotNotifier
    {
        public const int MaxAttempts = 5;
        private static readonly TimeSpan[] Backoff =
        [
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(30),
            TimeSpan.FromHours(2)
        ];

        private readonly VectarrPostgresDBContext _db;
        private readonly IWebhookDns _dns;
        private readonly IWebhookHttpSender _http;
        private readonly ILogger<WebhookDispatcher> _logger;

        public WebhookDispatcher(VectarrPostgresDBContext db, IWebhookDns dns, IWebhookHttpSender http, ILogger<WebhookDispatcher> logger)
        {
            _db = db;
            _dns = dns;
            _http = http;
            _logger = logger;
        }

        public async Task PublishAsync(int ownerIdentityId, string eventType, object data, CancellationToken cancellationToken)
        {
            var hooks = await _db.BuyerWebhooks
                .Where(hook => hook.OwnerIdentityId == ownerIdentityId && !hook.IsRemoved)
                .ToListAsync(cancellationToken);
            if (hooks.Count == 0)
            {
                return;
            }

            var payload = JsonSerializer.Serialize(new
            {
                id = "evt_" + Guid.NewGuid().ToString("N"),
                type = eventType,
                createdAt = DateTime.UtcNow,
                data
            });
            foreach (var hook in hooks)
            {
                _db.BuyerWebhookDeliveries.Add(new BuyerWebhookDelivery
                {
                    BuyerWebhookId = hook.Id,
                    EventType = eventType,
                    PayloadJson = payload,
                    State = "pending",
                    NextAttemptAt = DateTime.UtcNow
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<int> ProcessDueAsync(CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var due = await _db.BuyerWebhookDeliveries
                .Include(row => row.Webhook)
                .Where(row => row.State == "pending" && row.NextAttemptAt <= now)
                .OrderBy(row => row.NextAttemptAt)
                .Take(20)
                .ToListAsync(cancellationToken);
            foreach (var delivery in due)
            {
                await AttemptAsync(delivery, cancellationToken);
            }

            if (due.Count > 0)
            {
                await _db.SaveChangesAsync(cancellationToken);
            }

            return due.Count;
        }

        public async Task<int> SweepDeadlinesAsync(CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var lots = await _db.BidLots
                .Where(lot => !lot.IsRemoved && lot.BidDeadlineUtc != null && lot.BidDeadlineUtc <= now && lot.DeadlineNotifiedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var lot in lots)
            {
                lot.DeadlineNotifiedAt = now;
                lot.LastModified = now;
                await PublishAsync(lot.OwnerIdentityId, "lot.deadline_passed", new
                {
                    lotId = lot.PublicId,
                    bidDeadline = lot.BidDeadlineUtc
                }, cancellationToken);
            }

            if (lots.Count > 0)
            {
                await _db.SaveChangesAsync(cancellationToken);
            }

            return lots.Count;
        }

        private async Task AttemptAsync(BuyerWebhookDelivery delivery, CancellationToken cancellationToken)
        {
            var hook = delivery.Webhook;
            if (hook == null || hook.IsRemoved)
            {
                delivery.State = "failed";
                delivery.LastError = "Webhook was removed.";
                return;
            }

            delivery.AttemptCount++;
            if (!WebhookUrlGuard.TryValidate(hook.Url, await ResolveAsync(hook.Url, cancellationToken), out var uri, out var error))
            {
                delivery.State = "failed";
                delivery.LastError = error;
                return;
            }

            var unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var signature = WebhookSigner.Sign(hook.SigningSecret, unix, delivery.PayloadJson);
            var headers = new Dictionary<string, string>
            {
                [WebhookSigner.HeaderName] = signature,
                ["X-Vectarr-Timestamp"] = unix.ToString()
            };
            var (status, sendError) = await _http.SendAsync(uri!, delivery.PayloadJson, headers, cancellationToken);
            delivery.LastStatusCode = status == 0 ? null : status;
            if (status is >= 200 and < 300)
            {
                delivery.State = "delivered";
                delivery.DeliveredAt = DateTime.UtcNow;
                delivery.LastError = null;
                return;
            }

            delivery.LastError = sendError ?? ("HTTP " + status);
            if (delivery.AttemptCount >= MaxAttempts)
            {
                delivery.State = "failed";
                return;
            }

            var delay = Backoff[Math.Min(delivery.AttemptCount - 1, Backoff.Length - 1)];
            delivery.NextAttemptAt = DateTime.UtcNow.Add(delay);
            _logger.LogInformation("Webhook {WebhookId} attempt {Attempt} failed. Next try at {Next}.", hook.PublicId, delivery.AttemptCount, delivery.NextAttemptAt);
        }

        private async Task<IReadOnlyList<IPAddress>> ResolveAsync(string url, CancellationToken cancellationToken)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || IPAddress.TryParse(uri.IdnHost, out _))
            {
                return [];
            }

            try
            {
                return await _dns.ResolveAsync(uri.IdnHost, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Webhook DNS lookup failed for {Host}.", uri.IdnHost);
                return [];
            }
        }
    }

    public sealed class DnsWebhookResolver : IWebhookDns
    {
        public async Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
        {
            return await Dns.GetHostAddressesAsync(host, cancellationToken);
        }
    }

    public sealed class HttpWebhookSender : IWebhookHttpSender
    {
        private readonly HttpClient _http;

        public HttpWebhookSender(HttpClient http)
        {
            _http = http;
        }

        public async Task<(int StatusCode, string? Error)> SendAsync(Uri url, string body, IReadOnlyDictionary<string, string> headers, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            foreach (var header in headers)
            {
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            try
            {
                using var response = await _http.SendAsync(request, cancellationToken);
                return ((int)response.StatusCode, response.IsSuccessStatusCode ? null : "HTTP " + (int)response.StatusCode);
            }
            catch (Exception ex)
            {
                return (0, ex.Message);
            }
        }
    }

    public sealed class BidReceivedMailer
    {
        public const string ConfigKey = "BidNotifications:EmailEnabled";
        private readonly IEmailSender _email;
        private readonly IConfiguration _configuration;
        private readonly ILogger<BidReceivedMailer> _logger;

        public BidReceivedMailer(IEmailSender email, IConfiguration configuration, ILogger<BidReceivedMailer> logger)
        {
            _email = email;
            _configuration = configuration;
            _logger = logger;
        }

        public bool IsEnabled => _configuration.GetValue(ConfigKey, false);

        public async Task NotifyAsync(string? toEmail, string partNumber, string lotName, CancellationToken cancellationToken)
        {
            if (!IsEnabled || string.IsNullOrWhiteSpace(toEmail))
            {
                return;
            }

            var safePart = WebUtility.HtmlEncode(partNumber);
            var safeLot = WebUtility.HtmlEncode(lotName);
            var message = new MailMessage
            {
                From = new MailAddress("info@vectarr.com", "Vectarr"),
                Subject = "New bid on your part",
                Body = "<p>A shop sent a bid on <strong>" + safePart + "</strong> in " + safeLot + ".</p><p>Sign in to Vectarr to review it. This email does not include the shop name or your price breakdown.</p>",
                IsBodyHtml = true
            };
            message.To.Add(toEmail.Trim());
            try
            {
                await _email.SendAsync(message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not send the new-bid email for {Part}.", partNumber);
            }
        }
    }
}
