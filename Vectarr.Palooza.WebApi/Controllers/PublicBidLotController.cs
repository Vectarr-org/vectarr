using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// Anonymous cards for the instant-quote library. One published part is one card.
    /// No customer, shop, postal code, cost, markup, or price.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    [EnableRateLimiting(BidLotRoutes.RateLimitPolicy)]
    [Route(BidLotRoutes.PublicLots)]
    public class PublicBidLotController : ControllerBase
    {
        private readonly BidLotService _lots;

        public PublicBidLotController(BidLotService lots)
        {
            _lots = lots;
        }

        /// <summary>
        /// Published, still-open parts. A lot appears here only after a Vectarr admin publishes it.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<PublicBidLotListResponse>> List(CancellationToken cancellationToken)
        {
            return Ok(await _lots.ListPublicAsync(cancellationToken));
        }

        /// <summary>
        /// One published part, including a later closed or awarded status. Unknown and unpublished ids are 404.
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<PublicBidLotCard>> Get(string id, CancellationToken cancellationToken)
        {
            var card = await _lots.GetPublicAsync(id, cancellationToken);
            if (card == null)
            {
                return NotFound();
            }

            return Ok(card);
        }
    }
}
