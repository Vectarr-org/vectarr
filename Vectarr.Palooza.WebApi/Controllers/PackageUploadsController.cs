using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Jobs;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// Buyer package uploads. Send a zip of CAD and drawing files plus manifest.csv and lots.csv.
    /// The upload stays draft until the buyer or a Vectarr admin publishes it.
    /// </summary>
    [ApiController]
    [Authorize(Policy = BidLotRoutes.BuyerPolicy)]
    [EnableRateLimiting(BidLotRoutes.RateLimitPolicy)]
    [Route(BidLotRoutes.PackageUploads)]
    public class PackageUploadsController : ControllerBase
    {
        private readonly PackageUploadService _uploads;
        private readonly IUnitOfWork _unitOfWork;

        public PackageUploadsController(PackageUploadService uploads, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
        {
            _uploads = uploads;
            _unitOfWork = unitOfWork;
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

        /// <summary>Create a draft upload. Send the zip next.</summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] PackageUploadCreateBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            if (!IdempotencyRules.TryNormalizeKey(Request.Headers[IdempotencyRules.HeaderName].ToString(), out var key, out var keyError))
            {
                return BadRequest(new ApiMessage { Message = keyError! });
            }

            var result = await _uploads.CreateAsync(owner.IdentityId, ApiKeyId(), body?.ClientReference, key, cancellationToken);
            return Respond(result, result.Page);
        }

        /// <summary>Store the zip and run the upload validator. The package stays draft.</summary>
        [HttpPost("{id:guid}/archive")]
        [RequestSizeLimit(BidLotLimits.MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = BidLotLimits.MaxUploadBytes)]
        public async Task<IActionResult> Archive(Guid id, IFormFile? archive, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            if (archive == null)
            {
                return BadRequest(new ApiMessage { Message = "Send the zip in the archive field." });
            }

            var temp = Path.Combine(Path.GetTempPath(), "vectarr-package-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                await using (var input = archive.OpenReadStream())
                await using (var output = System.IO.File.Create(temp))
                {
                    await input.CopyToAsync(output, cancellationToken);
                }

                BidLotZipInspection inspection;
                await using (var zip = System.IO.File.OpenRead(temp))
                {
                    inspection = BidLotZipInspector.Read(zip);
                }

                var files = inspection.Files.Select(file => new BidLotSubmitFile
                {
                    RelativePath = file.RelativePath,
                    Length = file.Length,
                    Sha256 = file.Sha256,
                    Open = () =>
                    {
                        var zip = System.IO.File.OpenRead(temp);
                        var memory = new MemoryStream();
                        if (!BidLotZipInspector.TryCopyEntry(zip, file.RelativePath, memory, out _))
                        {
                            zip.Dispose();
                            memory.Dispose();
                            return Stream.Null;
                        }

                        zip.Dispose();
                        memory.Position = 0;
                        return memory;
                    }
                }).ToList();

                var result = await _uploads.AcceptArchiveAsync(owner.IdentityId, ApiKeyId(), id, inspection, files, cancellationToken);
                return Respond(result, result.Validation);
            }
            finally
            {
                if (System.IO.File.Exists(temp))
                {
                    System.IO.File.Delete(temp);
                }
            }
        }

        /// <summary>Status page for one upload: draft or published, counts, and lot rows.</summary>
        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _uploads.GetAsync(owner.IdentityId, id, cancellationToken);
            return Respond(result, result.Page);
        }

        /// <summary>Validation report: counts, errors, and warnings.</summary>
        [HttpGet("{id:guid}/validation")]
        public async Task<IActionResult> Validation(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _uploads.GetValidationAsync(owner.IdentityId, id, cancellationToken);
            return Respond(result, result.Validation);
        }

        /// <summary>Buyer publishes a validated package. Invalid packages stay draft.</summary>
        [HttpPost("{id:guid}/publish")]
        public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _uploads.PublishAsync(owner.IdentityId, id, "buyer", cancellationToken);
            return Respond(result, result.Page);
        }

        private IActionResult Respond(PackageUploadCommandResult result, object? body)
        {
            if (result.Message != null && body == null)
            {
                return StatusCode(result.StatusCode, new ApiMessage { Code = result.Code, Message = result.Message });
            }

            if (body == null)
            {
                return StatusCode(result.StatusCode);
            }

            return StatusCode(result.StatusCode, body);
        }

        private Guid? ApiKeyId()
        {
            return Guid.TryParse(User.FindFirst("api_key_id")?.Value, out var keyId) ? keyId : null;
        }

        private (int IdentityId, IActionResult? Error) Owner()
        {
            if (User.FindFirst("error_code")?.Value == OffPlatformContactPolicy.BannedCode)
            {
                return (0, StatusCode(StatusCodes.Status403Forbidden, new ApiMessage
                {
                    Code = OffPlatformContactPolicy.BannedCode,
                    Message = OffPlatformContactPolicy.BannedMessage
                }));
            }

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

        public sealed class PackageUploadCreateBody
        {
            public string? ClientReference { get; set; }
        }
    }
}
