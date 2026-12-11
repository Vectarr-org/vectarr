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
    /// Vectarr admins publish a package upload and read the alert queue for packages with errors or warnings.
    /// </summary>
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class PackageUploadAdminController : ControllerBase
    {
        private const string AdminOnlyMessage = "This action requires a Vectarr admin account.";
        private readonly PackageUploadService _uploads;
        private readonly IVectarrAdminService _admin;

        public PackageUploadAdminController(PackageUploadService uploads, IVectarrAdminService admin, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
        {
            _uploads = uploads;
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

        [HttpPost(BidLotRoutes.AdminPackageUploads + "/{id:guid}/publish")]
        public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            var result = await _uploads.PublishAsync(null, id, "admin", cancellationToken);
            if (result.Message != null && result.Page == null)
            {
                return StatusCode(result.StatusCode, new ApiMessage { Code = result.Code, Message = result.Message });
            }

            if (result.Page == null)
            {
                return StatusCode(result.StatusCode);
            }

            return StatusCode(result.StatusCode, result.Page);
        }

        [HttpGet(BidLotRoutes.AdminPackageAlerts)]
        public async Task<IActionResult> Alerts([FromQuery] string? status, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            var result = await _uploads.ListAlertsAsync(status, cancellationToken);
            return Ok(result.Alerts);
        }

        [HttpPost(BidLotRoutes.AdminPackageAlerts + "/{id:guid}/acknowledge")]
        public async Task<IActionResult> Acknowledge(Guid id, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            return await _uploads.AcknowledgeAlertAsync(id, cancellationToken) ? NoContent() : NotFound();
        }
    }
}
