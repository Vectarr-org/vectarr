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
        private readonly PartQaService _qa;

        public PublicBidLotController(BidLotService lots, PartQaService qa)
        {
            _lots = lots;
            _qa = qa;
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

        /// <summary>The off-platform contact rule and the error codes agents should handle.</summary>
        [HttpGet("/api/public/contact-policy")]
        public ActionResult<ContactPolicyResponse> Policy()
        {
            return Ok(new ContactPolicyResponse
            {
                Policy = OffPlatformContactPolicy.PolicyText,
                ErrorCodes = new Dictionary<string, string>
                {
                    [OffPlatformContactPolicy.BannedCode] = OffPlatformContactPolicy.BannedMessage,
                    [OffPlatformContactPolicy.UnderReviewCode] = "The content was saved and is held for review. Public readers do not see it. The author sees it as under review."
                }
            });
        }

        /// <summary>Public questions and the buyer's answer. Unpublished parts are 404. Held text has a null body.</summary>
        [HttpGet("{id}/questions")]
        public async Task<IActionResult> Questions(string id, [FromQuery] DateTime? updatedSince, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(id, out var partId))
            {
                return NotFound();
            }

            var result = await _qa.ListAsync(partId, Request.Headers.IfNoneMatch.ToString(), updatedSince, cancellationToken);
            if (!string.IsNullOrEmpty(result.ETag))
            {
                Response.Headers.ETag = result.ETag;
                Response.Headers.CacheControl = "private, no-cache";
            }

            if (result.NotModified)
            {
                return StatusCode(304);
            }

            return result.Questions == null ? NotFound() : Ok(result.Questions);
        }

        /// <summary>Ordered public history for one published part.</summary>
        [HttpGet("{id}/timeline")]
        public async Task<IActionResult> Timeline(string id, [FromQuery] DateTime? updatedSince, CancellationToken cancellationToken)
        {
            if (!Guid.TryParse(id, out var partId))
            {
                return NotFound();
            }

            var result = await _qa.TimelineAsync(partId, Request.Headers.IfNoneMatch.ToString(), updatedSince, cancellationToken);
            if (!string.IsNullOrEmpty(result.ETag))
            {
                Response.Headers.ETag = result.ETag;
                Response.Headers.CacheControl = "private, no-cache";
            }

            if (result.NotModified)
            {
                return StatusCode(304);
            }

            return result.Timeline == null ? NotFound() : Ok(result.Timeline);
        }
    }
}
