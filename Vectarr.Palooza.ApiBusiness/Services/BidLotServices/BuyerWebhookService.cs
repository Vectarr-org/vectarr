using System.Net;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Vectarr.Palooza.Classes.Webhooks;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.Model;

namespace Vectarr.Palooza.ApiBusiness.Services.BidLotServices
{
    public sealed class BuyerWebhookService
    {
        private readonly VectarrPostgresDBContext _db;
        private readonly IWebhookDns _dns;
        private readonly WebhookDispatcher _dispatcher;

        public BuyerWebhookService(VectarrPostgresDBContext db, IWebhookDns dns, WebhookDispatcher dispatcher)
        {
            _db = db;
            _dns = dns;
            _dispatcher = dispatcher;
        }

        public async Task<(int Status, object? Body)> CreateAsync(int ownerIdentityId, int? apiKeyId, string url, CancellationToken cancellationToken)
        {
            var resolved = await ResolveAsync(url, cancellationToken);
            if (!WebhookUrlGuard.TryValidate(url, resolved, out _, out var error))
            {
                return (400, new { message = error });
            }

            var secret = "whsec_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            var entity = new BuyerWebhook
            {
                PublicId = Guid.NewGuid(),
                OwnerIdentityId = ownerIdentityId,
                BuyerApiKeyId = apiKeyId,
                Url = url.Trim(),
                SigningSecret = secret
            };
            _db.BuyerWebhooks.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            return (201, new
            {
                id = entity.PublicId,
                url = entity.Url,
                apiKeyId = entity.BuyerApiKeyId,
                secret,
                createdAt = entity.CreatedDate
            });
        }

        public async Task<IReadOnlyList<object>> ListAsync(int ownerIdentityId, CancellationToken cancellationToken)
        {
            var hooks = await _db.BuyerWebhooks.AsNoTracking()
                .Where(hook => hook.OwnerIdentityId == ownerIdentityId && !hook.IsRemoved)
                .OrderByDescending(hook => hook.CreatedDate)
                .ToListAsync(cancellationToken);
            return hooks.Select(hook => (object)new
            {
                id = hook.PublicId,
                url = hook.Url,
                apiKeyId = hook.BuyerApiKeyId,
                createdAt = hook.CreatedDate
            }).ToList();
        }

        public async Task<bool> RevokeAsync(int ownerIdentityId, Guid publicId, CancellationToken cancellationToken)
        {
            var hook = await Owned(ownerIdentityId, publicId, cancellationToken);
            if (hook == null)
            {
                return false;
            }

            hook.IsRemoved = true;
            hook.LastModified = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task<(int Status, object? Body)> PingAsync(int ownerIdentityId, Guid publicId, CancellationToken cancellationToken)
        {
            var hook = await Owned(ownerIdentityId, publicId, cancellationToken);
            if (hook == null)
            {
                return (404, null);
            }

            await _dispatcher.PublishAsync(ownerIdentityId, "webhook.ping", new { webhookId = hook.PublicId }, cancellationToken);
            await _dispatcher.ProcessDueAsync(cancellationToken);
            var delivery = await _db.BuyerWebhookDeliveries.AsNoTracking()
                .Where(row => row.BuyerWebhookId == hook.Id && row.EventType == "webhook.ping")
                .OrderByDescending(row => row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            return (200, new
            {
                state = delivery?.State,
                attemptCount = delivery?.AttemptCount,
                lastStatusCode = delivery?.LastStatusCode,
                lastError = delivery?.LastError
            });
        }

        public async Task<IReadOnlyList<object>?> DeliveriesAsync(int ownerIdentityId, Guid publicId, CancellationToken cancellationToken)
        {
            var hook = await Owned(ownerIdentityId, publicId, cancellationToken);
            if (hook == null)
            {
                return null;
            }

            var rows = await _db.BuyerWebhookDeliveries.AsNoTracking()
                .Where(row => row.BuyerWebhookId == hook.Id)
                .OrderByDescending(row => row.Id)
                .Take(50)
                .ToListAsync(cancellationToken);
            return rows.Select(row => (object)new
            {
                id = row.Id,
                type = row.EventType,
                state = row.State,
                attemptCount = row.AttemptCount,
                nextAttemptAt = row.NextAttemptAt,
                deliveredAt = row.DeliveredAt,
                lastStatusCode = row.LastStatusCode,
                lastError = row.LastError,
                createdAt = row.CreatedDate
            }).ToList();
        }

        private async Task<BuyerWebhook?> Owned(int ownerIdentityId, Guid publicId, CancellationToken cancellationToken)
        {
            return await _db.BuyerWebhooks.FirstOrDefaultAsync(
                hook => hook.PublicId == publicId && hook.OwnerIdentityId == ownerIdentityId && !hook.IsRemoved,
                cancellationToken);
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
            catch
            {
                return [];
            }
        }
    }
}
