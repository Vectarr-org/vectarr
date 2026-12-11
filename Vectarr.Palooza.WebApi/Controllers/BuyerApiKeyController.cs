using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// Buyer API keys. Create, list, and revoke require a user JWT. The secret is returned once.
    /// A key cannot mint another key.
    /// </summary>
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [EnableRateLimiting(BidLotRoutes.RateLimitPolicy)]
    [Route(BidLotRoutes.Keys)]
    public class BuyerApiKeyController : ControllerBase
    {
        private readonly BuyerApiKeyService _keys;
        private readonly IUnitOfWork _unitOfWork;

        public BuyerApiKeyController(BuyerApiKeyService keys, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
        {
            _keys = keys;
            _unitOfWork = unitOfWork;
            if (httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true)
            {
                var email = httpContextAccessor.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!string.IsNullOrEmpty(email))
                {
                    unitOfWork.SetEmail(email);
                }
            }
        }

        [HttpPost]
        public async Task<ActionResult<BuyerApiKeyCreatedModel>> Create([FromBody] BuyerApiKeyCreateBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            try
            {
                var created = await _keys.CreateAsync(owner.IdentityId, owner.UserId, body?.Name ?? "", cancellationToken);
                return StatusCode(StatusCodes.Status201Created, created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new ApiMessage { Message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<ActionResult<BuyerApiKeyListResponse>> List(CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return Ok(await _keys.ListAsync(owner.IdentityId, cancellationToken));
        }

        [HttpPost("{id:guid}/revoke")]
        public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            if (!await _keys.RevokeAsync(owner.IdentityId, id, cancellationToken))
            {
                return NotFound();
            }

            return NoContent();
        }

        private (int IdentityId, int UserId, ActionResult? Error) Owner()
        {
            if (_unitOfWork.CurrentUser == null || _unitOfWork.Identity == null)
            {
                return (0, 0, Unauthorized(new ApiMessage { Message = "Sign in to manage API keys." }));
            }

            return (_unitOfWork.Identity.Id, _unitOfWork.CurrentUser.Id, null);
        }

        public sealed class BuyerApiKeyCreateBody
        {
            public string? Name { get; set; }
        }
    }
}
