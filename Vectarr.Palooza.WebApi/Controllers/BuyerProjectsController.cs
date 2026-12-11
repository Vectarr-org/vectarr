using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// A buyer's whole product. Same auth as bid lots: JWT or a buyer API key.
    /// Project orders are a separate path and respond 404 while ProjectOrders:Enabled is false.
    /// </summary>
    [ApiController]
    [Authorize(Policy = BidLotRoutes.BuyerPolicy)]
    [EnableRateLimiting(BidLotRoutes.RateLimitPolicy)]
    [Route(BuyerProjectRoutes.Projects)]
    public class BuyerProjectsController : ControllerBase
    {
        private readonly BuyerProjectService _projects;
        private readonly BuyerProjectOrderService _orders;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ProjectOrderOptions _orderOptions;

        public BuyerProjectsController(
            BuyerProjectService projects,
            BuyerProjectOrderService orders,
            IUnitOfWork unitOfWork,
            IHttpContextAccessor httpContextAccessor,
            IOptions<ProjectOrderOptions> orderOptions)
        {
            _projects = projects;
            _orders = orders;
            _unitOfWork = unitOfWork;
            _orderOptions = orderOptions.Value;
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
        public async Task<IActionResult> Create([FromBody] BuyerProjectCreateRequest request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.CreateAsync(owner.IdentityId, request, cancellationToken));
        }

        /// <summary>Read-only flag. Does not create or read an order.</summary>
        [HttpGet("features")]
        [AllowAnonymous]
        public IActionResult Features()
        {
            return Ok(new BuyerProjectFeaturesModel { ProjectOrdersEnabled = _orderOptions.Enabled });
        }

        [HttpGet]
        public async Task<IActionResult> List([FromQuery] DateTime? updatedSince, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.ListAsync(owner.IdentityId, updatedSince, Request.Headers.IfNoneMatch.ToString(), page, pageSize, cancellationToken));
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id, [FromQuery] DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.GetAsync(owner.IdentityId, id, Request.Headers.IfNoneMatch.ToString(), updatedSince, cancellationToken));
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] BuyerProjectUpdateRequest request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.UpdateAsync(owner.IdentityId, id, request, cancellationToken));
        }

        [HttpPost("{id:guid}/lots")]
        public async Task<IActionResult> AttachLots(Guid id, [FromBody] BuyerProjectAttachLotsRequest request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.AttachLotsAsync(owner.IdentityId, id, request.LotIds, cancellationToken));
        }

        [HttpPost("{id:guid}/parts/move")]
        public async Task<IActionResult> Move(Guid id, [FromBody] BuyerProjectMoveRequest request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.MovePartsAsync(owner.IdentityId, id, request, cancellationToken));
        }

        [HttpPut("{id:guid}/lots/{lotId:guid}")]
        public async Task<IActionResult> SetSplit(Guid id, Guid lotId, [FromBody] BuyerProjectLotUpdateRequest request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.SetLotSplitAsync(owner.IdentityId, id, lotId, request.SplitBidding, cancellationToken));
        }

        [HttpPost("{id:guid}/packages")]
        public async Task<IActionResult> AddPackage(Guid id, [FromBody] BuyerProjectPackageRequest request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.AddPackageAsync(owner.IdentityId, id, request, cancellationToken));
        }

        [HttpDelete("{id:guid}/packages/{packageId:guid}")]
        public async Task<IActionResult> RemovePackage(Guid id, Guid packageId, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.RemovePackageAsync(owner.IdentityId, id, packageId, cancellationToken));
        }

        [HttpGet("{id:guid}/comparison")]
        public async Task<IActionResult> Comparison(Guid id, [FromQuery] DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.CompareAsync(owner.IdentityId, id, Request.Headers.IfNoneMatch.ToString(), updatedSince, cancellationToken));
        }

        [HttpGet("{id:guid}/status")]
        public async Task<IActionResult> Status(Guid id, [FromQuery] DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.StatusAsync(owner.IdentityId, id, Request.Headers.IfNoneMatch.ToString(), updatedSince, cancellationToken));
        }

        [HttpPost("{id:guid}/bids/{bidId:guid}/decline")]
        public async Task<IActionResult> DeclineBid(Guid id, Guid bidId, [FromBody] BuyerProjectDeclineRequest? request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.DeclineBidAsync(owner.IdentityId, id, bidId, request?.Reason, cancellationToken));
        }

        [HttpPost("{id:guid}/lots/{lotId:guid}/decline")]
        public async Task<IActionResult> DeclineLot(Guid id, Guid lotId, [FromBody] BuyerProjectDeclineRequest? request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.DeclineLotAsync(owner.IdentityId, id, lotId, request?.Reason, cancellationToken));
        }

        [HttpPost("{id:guid}/awards")]
        public async Task<IActionResult> Award(Guid id, [FromBody] BuyerProjectAwardRequest request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.AwardAsync(id, request.BidId, owner.IdentityId, false, owner.IdentityId, cancellationToken));
        }

        [HttpPut("{id:guid}/parts/{partId:guid}/questions")]
        public async Task<IActionResult> Questions(Guid id, Guid partId, [FromBody] BuyerProjectQuestionsRequest request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.SetQuestionsAsync(id, partId, request.Open, owner.IdentityId, false, cancellationToken));
        }

        [HttpPut("{id:guid}/parts/{partId:guid}/progress")]
        public async Task<IActionResult> Progress(Guid id, Guid partId, [FromBody] BuyerProjectProgressRequest request, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.SetProgressAsync(id, partId, request.Status, owner.IdentityId, null, false, cancellationToken));
        }

        /// <summary>Feature-flagged. Does not charge a card. 404 while ProjectOrders:Enabled is false.</summary>
        [HttpGet("{id:guid}/orders")]
        public async Task<IActionResult> GetOrder(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.FromOrder(await _orders.GetAsync(owner.IdentityId, id, null, cancellationToken));
        }

        [HttpGet("{id:guid}/orders/{orderId:guid}")]
        public async Task<IActionResult> GetOrderById(Guid id, Guid orderId, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.FromOrder(await _orders.GetAsync(owner.IdentityId, id, orderId, cancellationToken));
        }

        /// <summary>Feature-flagged. Does not charge a card.</summary>
        [HttpPost("{id:guid}/orders")]
        public async Task<IActionResult> CreateOrder(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.FromOrder(await _orders.CreateAsync(owner.IdentityId, id, cancellationToken));
        }

        /// <summary>Stub. Records that nothing was charged.</summary>
        [HttpPost("{id:guid}/orders/{orderId:guid}/charge")]
        public async Task<IActionResult> Charge(Guid id, Guid orderId, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            return BuyerProjectResponses.FromOrder(await _orders.ChargeAsync(owner.IdentityId, id, orderId, cancellationToken));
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

            return (0, Unauthorized(new ApiMessage { Message = "Sign in or send a buyer API key." }));
        }
    }
}
