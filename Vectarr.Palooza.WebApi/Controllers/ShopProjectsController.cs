using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>Shops bid on published projects only. Another buyer's unpublished project is 404.</summary>
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [EnableRateLimiting(BidLotRoutes.RateLimitPolicy)]
    [Route(BuyerProjectRoutes.ShopProjects)]
    public class ShopProjectsController : ControllerBase
    {
        private readonly BuyerProjectService _projects;
        private readonly IUnitOfWork _unitOfWork;

        public ShopProjectsController(BuyerProjectService projects, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
        {
            _projects = projects;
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

        [HttpGet]
        public async Task<IActionResult> List([FromQuery] DateTime? updatedSince, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
        {
            var shop = Shop();
            if (shop.Error != null)
            {
                return shop.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.ListShopAsync(updatedSince, Request.Headers.IfNoneMatch.ToString(), page, pageSize, cancellationToken));
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id, [FromQuery] DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var shop = Shop();
            if (shop.Error != null)
            {
                return shop.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.GetShopAsync(shop.WorkshopId, id, Request.Headers.IfNoneMatch.ToString(), updatedSince, cancellationToken));
        }

        [HttpPost("{id:guid}/bids")]
        public async Task<IActionResult> Bid(Guid id, [FromBody] BuyerProjectBidRequest request, CancellationToken cancellationToken)
        {
            var shop = Shop();
            if (shop.Error != null)
            {
                return shop.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.SubmitBidAsync(shop.WorkshopId, id, request, cancellationToken));
        }

        [HttpPost("{id:guid}/bids/{bidId:guid}/withdraw")]
        public async Task<IActionResult> Withdraw(Guid id, Guid bidId, CancellationToken cancellationToken)
        {
            var shop = Shop();
            if (shop.Error != null)
            {
                return shop.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.WithdrawBidAsync(shop.WorkshopId, id, bidId, cancellationToken));
        }

        [HttpPut("{id:guid}/parts/{partId:guid}/progress")]
        public async Task<IActionResult> Progress(Guid id, Guid partId, [FromBody] BuyerProjectProgressRequest request, CancellationToken cancellationToken)
        {
            var shop = Shop();
            if (shop.Error != null)
            {
                return shop.Error;
            }

            return BuyerProjectResponses.From(Response, await _projects.SetProgressAsync(id, partId, request.Status, null, shop.WorkshopId, false, cancellationToken));
        }

        private (int WorkshopId, IActionResult? Error) Shop()
        {
            if (_unitOfWork.Workshop == null)
            {
                return (0, StatusCode(StatusCodes.Status403Forbidden, new ApiMessage { Message = "Sign in with a shop account." }));
            }

            return (_unitOfWork.Workshop.Id, null);
        }
    }
}
