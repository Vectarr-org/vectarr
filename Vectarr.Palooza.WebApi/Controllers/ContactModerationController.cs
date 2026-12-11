using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vectarr.Palooza.ApiBusiness.IServices.IUserServices;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// Vectarr admins review held contact details and ban accounts or API keys.
    /// </summary>
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [Route("api/admin")]
    public class ContactModerationController : ControllerBase
    {
        private readonly ContactModerationService _moderation;
        private readonly IVectarrAdminService _admin;
        private readonly IUnitOfWork _unitOfWork;

        public ContactModerationController(ContactModerationService moderation, IVectarrAdminService admin, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
        {
            _moderation = moderation;
            _admin = admin;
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

        [HttpGet("contact-flags")]
        public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] string? contentType, [FromQuery] int? authorIdentityId, CancellationToken cancellationToken)
        {
            return Result(await _moderation.ListAsync(_admin.IsCurrentUserVectarrAdmin(), status, contentType, authorIdentityId, cancellationToken));
        }

        [HttpGet("contact-flags/{id:guid}")]
        public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        {
            return Result(await _moderation.GetAsync(_admin.IsCurrentUserVectarrAdmin(), id, cancellationToken));
        }

        [HttpPost("contact-flags/{id:guid}/clear")]
        public async Task<IActionResult> Clear(Guid id, [FromBody] ModerationReasonBody? body, CancellationToken cancellationToken)
        {
            return Result(await _moderation.ClearAsync(IsAdmin(), AdminId(), id, body?.Reason, cancellationToken));
        }

        [HttpPost("contact-flags/{id:guid}/remove")]
        public async Task<IActionResult> Remove(Guid id, [FromBody] ModerationReasonBody? body, CancellationToken cancellationToken)
        {
            return Result(await _moderation.RemoveAsync(IsAdmin(), AdminId(), id, body?.Reason, cancellationToken));
        }

        [HttpPost("accounts/{identityId:int}/ban")]
        public async Task<IActionResult> BanAccount(int identityId, [FromBody] ModerationReasonBody? body, CancellationToken cancellationToken)
        {
            return Result(await _moderation.BanUserAsync(IsAdmin(), AdminId(), identityId, body?.Reason, cancellationToken));
        }

        [HttpPost("accounts/{identityId:int}/unban")]
        public async Task<IActionResult> UnbanAccount(int identityId, [FromBody] ModerationReasonBody? body, CancellationToken cancellationToken)
        {
            return Result(await _moderation.UnbanUserAsync(IsAdmin(), AdminId(), identityId, body?.Reason, cancellationToken));
        }

        [HttpPost("api-keys/{id:guid}/ban")]
        public async Task<IActionResult> BanKey(Guid id, [FromBody] ModerationReasonBody? body, CancellationToken cancellationToken)
        {
            return Result(await _moderation.BanKeyAsync(IsAdmin(), AdminId(), id, body?.Reason, cancellationToken));
        }

        [HttpPost("api-keys/{id:guid}/unban")]
        public async Task<IActionResult> UnbanKey(Guid id, [FromBody] ModerationReasonBody? body, CancellationToken cancellationToken)
        {
            return Result(await _moderation.UnbanKeyAsync(IsAdmin(), AdminId(), id, body?.Reason, cancellationToken));
        }

        [HttpGet("moderation-audits")]
        public async Task<IActionResult> Audits(CancellationToken cancellationToken)
        {
            return Result(await _moderation.AuditsAsync(IsAdmin(), cancellationToken));
        }

        private bool IsAdmin() => _admin.IsCurrentUserVectarrAdmin();

        private int AdminId() => _unitOfWork.Identity?.Id ?? 0;

        private IActionResult Result(ModerationResult result)
        {
            if (result.StatusCode == 204)
            {
                return NoContent();
            }

            if (result.Body != null)
            {
                return StatusCode(result.StatusCode, result.Body);
            }

            if (result.Message == null)
            {
                return StatusCode(result.StatusCode);
            }

            return StatusCode(result.StatusCode, new ApiMessage { Code = result.Code, Message = result.Message });
        }

        public sealed class ModerationReasonBody
        {
            public string? Reason { get; set; }
        }
    }
}
