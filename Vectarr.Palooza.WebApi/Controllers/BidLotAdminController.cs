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
    /// Vectarr admins publish a bid lot before its parts show on the public library.
    /// </summary>
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [Route(BidLotRoutes.AdminLots)]
    public class BidLotAdminController : ControllerBase
    {
        private const string AdminOnlyMessage = "This action requires a Vectarr admin account.";
        private readonly BidLotService _lots;
        private readonly IVectarrAdminService _admin;

        public BidLotAdminController(BidLotService lots, IVectarrAdminService admin, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
        {
            _lots = lots;
            _admin = admin;
            if (httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true)
            {
                var email = httpContextAccessor.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!string.IsNullOrEmpty(email))
                {
                    unitOfWork.SetEmail(email);
                }
            }
        }

        [HttpPost("{id:guid}/publish")]
        public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            if (!await _lots.SetPublishedAsync(id, publish: true, cancellationToken))
            {
                return NotFound();
            }

            return NoContent();
        }

        [HttpPost("{id:guid}/unpublish")]
        public async Task<IActionResult> Unpublish(Guid id, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            if (!await _lots.SetPublishedAsync(id, publish: false, cancellationToken))
            {
                return NotFound();
            }

            return NoContent();
        }
    }
}
