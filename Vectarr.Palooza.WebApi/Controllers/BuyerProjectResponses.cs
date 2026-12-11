using Microsoft.AspNetCore.Mvc;
using Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices;
using Vectarr.Palooza.Classes.BidLots;

namespace Vectarr.Palooza.WebApi.Controllers
{
    internal static class BuyerProjectResponses
    {
        public static IActionResult From(HttpResponse response, BuyerProjectResult result)
        {
            if (!string.IsNullOrEmpty(result.ETag))
            {
                response.Headers.ETag = result.ETag;
                response.Headers.CacheControl = "private, no-cache";
            }

            if (result.NotModified)
            {
                return new StatusCodeResult(304);
            }

            if (result.StatusCode == 404 && result.Message == null)
            {
                return new NotFoundResult();
            }

            object? body = result.Project;
            if (body == null)
            {
                body = result.Bid;
            }

            if (body == null)
            {
                body = result.Comparison;
            }

            if (body == null)
            {
                body = result.Status;
            }

            if (body == null)
            {
                body = result.List;
            }

            if (body == null)
            {
                return new ObjectResult(new ApiMessage { Message = result.Message ?? "" }) { StatusCode = result.StatusCode };
            }

            return new ObjectResult(body) { StatusCode = result.StatusCode };
        }

        public static IActionResult FromOrder(BuyerProjectOrderResult result)
        {
            if (result.Order == null)
            {
                if (result.StatusCode == 404 && result.Message == null)
                {
                    return new NotFoundResult();
                }

                return new ObjectResult(new ApiMessage { Message = result.Message ?? "" }) { StatusCode = result.StatusCode };
            }

            return new ObjectResult(result.Order) { StatusCode = result.StatusCode };
        }
    }
}
