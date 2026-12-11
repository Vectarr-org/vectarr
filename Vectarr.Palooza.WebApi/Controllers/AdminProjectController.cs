using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Vectarr.Palooza.ApiBusiness.IServices.IUserServices;
using Vectarr.Palooza.ApiBusiness.Services.Projects;
using Vectarr.Palooza.Classes.Projects;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// Vectarr-admin project BOM. Uses the same IsVectarrAdmin check as Account/AuthInfo.
    /// </summary>
    [Route("api/admin/projects")]
    public class AdminProjectController : SystemController
    {
        private const string AdminOnlyMessage = "This action requires a Vectarr admin account.";

        private readonly ProjectService _projects;
        private readonly IVectarrAdminService _admin;

        public AdminProjectController(
            IUnitOfWork unitOfWork,
            IHttpContextAccessor httpContextAccessor,
            ProjectService projects,
            IVectarrAdminService admin) : base(unitOfWork, httpContextAccessor)
        {
            _projects = projects;
            _admin = admin;
        }

        [HttpGet]
        public async Task<IActionResult> List(CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Ok(await _projects.ListAsync(cancellationToken));
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] ProjectWriteRequest? request, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.CreateAsync(request, Actor(), cancellationToken), StatusCodes.Status201Created);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.GetAsync(id, cancellationToken), StatusCodes.Status200OK);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] ProjectWriteRequest? request, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.UpdateAsync(id, request, Actor(), cancellationToken), StatusCodes.Status200OK);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.DeleteAsync(id, cancellationToken), StatusCodes.Status204NoContent);
        }

        [HttpPost("{id:int}/lines")]
        public async Task<IActionResult> AddLine(int id, [FromBody] ProjectLineWriteRequest? request, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.AddLineAsync(id, request, Actor(), cancellationToken), StatusCodes.Status201Created);
        }

        [HttpPut("{id:int}/lines/{lineId:int}")]
        public async Task<IActionResult> UpdateLine(int id, int lineId, [FromBody] ProjectLineWriteRequest? request, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.UpdateLineAsync(id, lineId, request, Actor(), cancellationToken), StatusCodes.Status200OK);
        }

        [HttpDelete("{id:int}/lines/{lineId:int}")]
        public async Task<IActionResult> DeleteLine(int id, int lineId, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.DeleteLineAsync(id, lineId, Actor(), cancellationToken), StatusCodes.Status204NoContent);
        }

        [HttpPost("{id:int}/lines/bulk")]
        public async Task<IActionResult> Bulk(int id, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            var json = await ReadBodyAsync(cancellationToken);
            if (!ProjectBulkUpdateParser.TryParse(json, out var update, out var error))
            {
                return BadRequest(new ProjectMessage(error ?? "Invalid bulk update."));
            }

            return Respond(await _projects.BulkUpdateAsync(id, update, Actor(), cancellationToken), StatusCodes.Status200OK);
        }

        [HttpPost("{id:int}/lines/{lineId:int}/options")]
        public async Task<IActionResult> AddOption(int id, int lineId, [FromBody] ProjectOptionWriteRequest? request, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.AddOptionAsync(id, lineId, request, Actor(), cancellationToken), StatusCodes.Status201Created);
        }

        [HttpPut("{id:int}/lines/{lineId:int}/options/{optionId:int}")]
        public async Task<IActionResult> UpdateOption(int id, int lineId, int optionId, [FromBody] ProjectOptionWriteRequest? request, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.UpdateOptionAsync(id, lineId, optionId, request, Actor(), cancellationToken), StatusCodes.Status200OK);
        }

        [HttpDelete("{id:int}/lines/{lineId:int}/options/{optionId:int}")]
        public async Task<IActionResult> DeleteOption(int id, int lineId, int optionId, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.DeleteOptionAsync(id, lineId, optionId, Actor(), cancellationToken), StatusCodes.Status204NoContent);
        }

        /// <summary>
        /// text/csv body, or JSON <c>{ "csv": "..." }</c>. Blank cells do not clear stored values.
        /// </summary>
        [HttpPost("{id:int}/import")]
        [RequestSizeLimit(ProjectService.MaxImportCharacters)]
        public async Task<IActionResult> Import(int id, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            var body = await ReadBodyAsync(cancellationToken);
            if (body.Length > ProjectService.MaxImportCharacters)
            {
                return StatusCode(StatusCodes.Status413PayloadTooLarge, new ProjectMessage("The CSV is too large."));
            }

            var csv = ExtractCsv(body);
            return Respond(await _projects.ImportAsync(id, csv, Actor(), cancellationToken), StatusCodes.Status200OK);
        }

        [HttpPost("{id:int}/share")]
        public async Task<IActionResult> CreateShare(int id, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.CreateShareAsync(id, Actor(), cancellationToken), StatusCodes.Status201Created);
        }

        [HttpPost("{id:int}/share/rotate")]
        public async Task<IActionResult> RotateShare(int id, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.RotateShareAsync(id, Actor(), cancellationToken), StatusCodes.Status200OK);
        }

        [HttpPost("{id:int}/share/revoke")]
        public async Task<IActionResult> RevokeShare(int id, CancellationToken cancellationToken)
        {
            var forbidden = ForbidIfNotAdmin();
            if (forbidden != null)
            {
                return forbidden;
            }

            return Respond(await _projects.RevokeShareAsync(id, Actor(), cancellationToken), StatusCodes.Status204NoContent);
        }

        private IActionResult? ForbidIfNotAdmin()
        {
            if (!_admin.IsCurrentUserVectarrAdmin())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ProjectMessage(AdminOnlyMessage));
            }

            return null;
        }

        private string Actor()
        {
            var identity = UnitOfWork.Identity;
            var name = string.Join(" ", new[] { identity?.FirstName, identity?.LastName }
                .Where(part => !string.IsNullOrWhiteSpace(part))
                .Select(part => part!.Trim()));
            if (!string.IsNullOrEmpty(name))
            {
                return name;
            }

            return UnitOfWork.CurrentUser?.Email ?? "Vectarr";
        }

        private async Task<string> ReadBodyAsync(CancellationToken cancellationToken)
        {
            using var reader = new StreamReader(Request.Body, Encoding.UTF8);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        private string ExtractCsv(string body)
        {
            var contentType = Request.ContentType ?? "";
            var looksLikeJson = contentType.Contains("json", StringComparison.OrdinalIgnoreCase)
                || body.TrimStart().StartsWith('{');
            if (!looksLikeJson)
            {
                return body;
            }

            try
            {
                using var doc = JsonDocument.Parse(body);
                foreach (var property in doc.RootElement.EnumerateObject())
                {
                    if (string.Equals(property.Name, "csv", StringComparison.OrdinalIgnoreCase)
                        && property.Value.ValueKind == JsonValueKind.String)
                    {
                        return property.Value.GetString() ?? "";
                    }
                }
            }
            catch (JsonException)
            {
                return body;
            }

            return "";
        }

        private ActionResult Respond<T>(ProjectCommandResult<T> result, int status)
        {
            if (result.NotFound)
            {
                return NotFound();
            }

            if (result.Conflict)
            {
                return Conflict(new ProjectMessage(result.Error ?? "Conflict."));
            }

            if (result.Error != null)
            {
                return BadRequest((object?)result.Value ?? new ProjectMessage(result.Error));
            }

            if (status == StatusCodes.Status204NoContent)
            {
                return NoContent();
            }

            return StatusCode(status, result.Value);
        }
    }
}
