using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vectarr.Palooza.ApiBusiness.IServices.IUserServices;
using Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>Vectarr admins publish a project and can award or update status on the buyer's behalf.</summary>
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [Route(BuyerProjectRoutes.AdminProjects)]
    public class BuyerProjectAdminController : ControllerBase
    {
        private const string AdminOnlyMessage = "This action requires a Vectarr admin account.";
        private readonly BuyerProjectService _projects;
        private readonly BuyerProjectOrderService _orders;
        private readonly IVectarrAdminService _admin;
        private readonly IUnitOfWork _unitOfWork;

        public BuyerProjectAdminController(
            BuyerProjectService projects,
            BuyerProjectOrderService orders,
            IVectarrAdminService admin,
            IUnitOfWork unitOfWork,
            IHttpContextAccessor httpContextAccessor)
        {
            _projects = projects;
            _orders = orders;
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

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id, [FromQuery] DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            return BuyerProjectResponses.From(Response, await _projects.GetAdminAsync(id, Request.Headers.IfNoneMatch.ToString(), updatedSince, cancellationToken));
        }

        [HttpPost("{id:guid}/publish")]
        public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            if (!await _projects.SetPublishedAsync(id, true, cancellationToken))
            {
                return NotFound();
            }

            return NoContent();
        }

        [HttpPost("{id:guid}/unpublish")]
        public async Task<IActionResult> Unpublish(Guid id, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            if (!await _projects.SetPublishedAsync(id, false, cancellationToken))
            {
                return NotFound();
            }

            return NoContent();
        }

        [HttpPost("{id:guid}/awards")]
        public async Task<IActionResult> Award(Guid id, [FromBody] BuyerProjectAwardRequest request, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            if (_unitOfWork.Identity == null)
            {
                return Unauthorized(new ApiMessage { Message = "Sign in is required." });
            }

            return BuyerProjectResponses.From(Response, await _projects.AwardAsync(id, request.BidId, _unitOfWork.Identity.Id, true, null, cancellationToken));
        }

        [HttpPut("{id:guid}/parts/{partId:guid}/questions")]
        public async Task<IActionResult> Questions(Guid id, Guid partId, [FromBody] BuyerProjectQuestionsRequest request, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            return BuyerProjectResponses.From(Response, await _projects.SetQuestionsAsync(id, partId, request.Open, null, true, cancellationToken));
        }

        [HttpPut("{id:guid}/parts/{partId:guid}/progress")]
        public async Task<IActionResult> Progress(Guid id, Guid partId, [FromBody] BuyerProjectProgressRequest request, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            return BuyerProjectResponses.From(Response, await _projects.SetProgressAsync(id, partId, request.Status, null, null, true, cancellationToken));
        }

        [HttpPost("{id:guid}/orders/{orderId:guid}/invoice")]
        public async Task<IActionResult> CreateInvoice(Guid id, Guid orderId, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            return BuyerProjectResponses.FromOrder(await _orders.CreateDraftInvoiceAsync(true, id, orderId, cancellationToken));
        }

        [HttpPost("{id:guid}/orders/{orderId:guid}/invoice/send")]
        public async Task<IActionResult> SendInvoice(Guid id, Guid orderId, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            return BuyerProjectResponses.FromOrder(await _orders.FinalizeInvoiceAsync(true, id, orderId, cancellationToken));
        }

        [HttpPost("{id:guid}/orders/{orderId:guid}/mark-paid")]
        public async Task<IActionResult> MarkPaid(Guid id, Guid orderId, [FromBody] BuyerProjectMarkPaidRequest request, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            if (_unitOfWork.Identity == null)
            {
                return Unauthorized(new ApiMessage { Message = "Sign in is required." });
            }

            return BuyerProjectResponses.FromOrder(await _orders.MarkPaidAsync(_unitOfWork.Identity.Id, true, id, orderId, request, cancellationToken));
        }

        [HttpPost("{id:guid}/orders/{orderId:guid}/status")]
        public async Task<IActionResult> OrderStatus(Guid id, Guid orderId, [FromBody] BuyerProjectProgressRequest request, CancellationToken cancellationToken)
        {
            var gate = Admin();
            if (gate != null)
            {
                return gate;
            }

            return BuyerProjectResponses.FromOrder(await _orders.SetProgressStatusAsync(true, id, orderId, request.Status, cancellationToken));
        }

        private IActionResult? Admin()
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = AdminOnlyMessage });
            }

            return null;
        }
    }
}
