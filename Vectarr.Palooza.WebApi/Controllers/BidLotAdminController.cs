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
    /// Vectarr admins publish a bid lot before its parts show on the public library,
    /// and move parts they uploaded for a client to that client's account.
    /// </summary>
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [Route(BidLotRoutes.AdminLots)]
    public class BidLotAdminController : ControllerBase
    {
        private const string AdminOnlyMessage = "This action requires a Vectarr admin account.";
        private readonly BidLotService _lots;
        private readonly BidLotTransferService _transfer;
        private readonly PartQaService _qa;
        private readonly IVectarrAdminService _admin;
        private readonly IUnitOfWork _unitOfWork;

        public BidLotAdminController(BidLotService lots, BidLotTransferService transfer, PartQaService qa, IVectarrAdminService admin, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
        {
            _lots = lots;
            _transfer = transfer;
            _qa = qa;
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

        /// <summary>Lots and parts on one account. Without accountId, the signed-in admin's own.</summary>
        [HttpGet]
        public async Task<IActionResult> List([FromQuery] int? accountId, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            var body = await _transfer.ListAsync(accountId ?? _unitOfWork.Identity?.Id ?? 0, cancellationToken);
            return body == null ? NotFound(new ApiMessage { Message = "That account was not found." }) : Ok(body);
        }

        /// <summary>Finds an account by name, email, or company.</summary>
        [HttpGet("accounts")]
        public async Task<IActionResult> Accounts([FromQuery] string? search, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            return Ok(await _transfer.SearchAccountsAsync(search, cancellationToken));
        }

        /// <summary>Moves the selected parts from one account to another. All of them move, or none do.</summary>
        [HttpPost("transfer")]
        public async Task<IActionResult> Transfer([FromBody] BidLotTransferRequest? body, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            var result = await _transfer.TransferAsync(_unitOfWork.Identity?.Id ?? 0, body, cancellationToken);
            return result.Body == null
                ? StatusCode(result.StatusCode, new ApiMessage { Message = result.Message ?? "" })
                : Ok(result.Body);
        }

        [HttpPost("questions/{questionId:guid}/hide")]
        public async Task<IActionResult> HideQuestion(Guid questionId, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            return await _qa.HideQuestionAsync(questionId, cancellationToken) ? NoContent() : NotFound();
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

        [HttpPost("{id:guid}/parts/{partId:guid}/bids")]
        public async Task<IActionResult> RecordBid(Guid id, Guid partId, [FromBody] ReceivedBidBody? body, CancellationToken cancellationToken)
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            var bidId = await _lots.RecordReceivedBidAsync(id, partId, body?.Amount, body?.Currency, body?.LeadTimeDays ?? body?.LeadDays, body?.Notes, cancellationToken, body?.EstimatedShipping);
            return bidId == null ? NotFound() : Ok(new { id = bidId });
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

        public sealed class ReceivedBidBody
        {
            public decimal? Amount { get; set; }
            public string? Currency { get; set; }
            public int? LeadTimeDays { get; set; }
            public int? LeadDays { get; set; }
            /// <summary>Estimated shipping. Display only. Not added to amount.</summary>
            public decimal? EstimatedShipping { get; set; }
            public string? Notes { get; set; }
        }
    }
}
