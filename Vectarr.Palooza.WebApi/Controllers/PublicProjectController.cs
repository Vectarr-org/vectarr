using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Vectarr.Palooza.ApiBusiness.Services.Projects;
using Vectarr.Palooza.Classes.Projects;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// Anonymous customer view of a project. The token is unguessable and is not an account.
    /// Unknown and revoked tokens both answer 404.
    /// CORS for this route is the app-wide AllowAllOrigins policy, which includes
    /// https://vectarr.com and https://www.vectarr.com. ETag is exposed so the page can poll.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/public/projects")]
    public class PublicProjectController : ControllerBase
    {
        private readonly ProjectService _projects;

        public PublicProjectController(ProjectService projects)
        {
            _projects = projects;
        }

        [HttpGet("{token}")]
        public async Task<IActionResult> Get(string token, [FromQuery] DateTimeOffset? updatedSince, CancellationToken cancellationToken)
        {
            var header = await _projects.ReadPublicAsync(token, includeBody: false, cancellationToken);
            if (header == null)
            {
                return NotFound();
            }

            WriteValidators(header);
            if (ProjectCacheValidators.IsNotModified(header.Version, header.UpdatedAt, Request.Headers.IfNoneMatch.ToString(), updatedSince))
            {
                return StatusCode(StatusCodes.Status304NotModified);
            }

            var full = await _projects.ReadPublicAsync(token, includeBody: true, cancellationToken);
            if (full?.Body == null)
            {
                return NotFound();
            }

            WriteValidators(full);
            return Ok(full.Body);
        }

        private void WriteValidators(PublicProjectHit hit)
        {
            Response.GetTypedHeaders().ETag = new EntityTagHeaderValue("\"" + hit.Version + "\"", isWeak: true);
            Response.Headers.CacheControl = "private, no-cache";
        }
    }
}
