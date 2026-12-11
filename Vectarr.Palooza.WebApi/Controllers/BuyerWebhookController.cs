using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// Buyer webhooks. The signing secret is returned only by create. Private and loopback URLs are rejected.
    /// </summary>
    [ApiController]
    [Authorize(Policy = BidLotRoutes.BuyerPolicy)]
    [EnableRateLimiting(BidLotRoutes.RateLimitPolicy)]
    [Route("api/buyer/webhooks")]
    public class BuyerWebhookController : ControllerBase
    {
        private readonly BuyerWebhookService _webhooks;
        private readonly IUnitOfWork _unitOfWork;

        public BuyerWebhookController(BuyerWebhookService webhooks, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
        {
            _webhooks = webhooks;
            _unitOfWork = unitOfWork;
            if (httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true
                && httpContextAccessor.HttpContext.User.FindFirst("auth_method")?.Value != "api_key")
            {
                var email = httpContextAccessor.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!string.IsNullOrEmpty(email))
                {
                    unitOfWork.SetEmail(email);
                }
            }
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] WebhookCreateBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var (status, payload) = await _webhooks.CreateAsync(owner.IdentityId, body?.ApiKeyId, body?.Url ?? "", cancellationToken);
            return StatusCode(status, payload);
        }

        [HttpGet]
        public async Task<IActionResult> List(CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return Ok(new { webhooks = await _webhooks.ListAsync(owner.IdentityId, cancellationToken) });
        }

        [HttpPost("{id:guid}/ping")]
        public async Task<IActionResult> Ping(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var (status, payload) = await _webhooks.PingAsync(owner.IdentityId, id, cancellationToken);
            return payload == null ? NotFound() : StatusCode(status, payload);
        }

        [HttpGet("{id:guid}/deliveries")]
        public async Task<IActionResult> Deliveries(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var rows = await _webhooks.DeliveriesAsync(owner.IdentityId, id, cancellationToken);
            return rows == null ? NotFound() : Ok(new { deliveries = rows });
        }

        [HttpPost("{id:guid}/revoke")]
        public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return await _webhooks.RevokeAsync(owner.IdentityId, id, cancellationToken) ? NoContent() : NotFound();
        }

        private (int IdentityId, IActionResult? Error) Owner()
        {
            if (User.FindFirst("auth_method")?.Value == "api_key"
                && int.TryParse(User.FindFirst("identity_id")?.Value, out var fromKey))
            {
                return (fromKey, null);
            }

            if (_unitOfWork.Identity != null)
            {
                return (_unitOfWork.Identity.Id, null);
            }

            return (0, Unauthorized());
        }

        public sealed class WebhookCreateBody
        {
            public string? Url { get; set; }
            public int? ApiKeyId { get; set; }
        }
    }
}
