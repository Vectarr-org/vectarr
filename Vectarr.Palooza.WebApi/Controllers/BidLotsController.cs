using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.DataAccess;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// Buyer bid lots. Authorize with a JWT bearer token or an X-Api-Key / Authorization: ApiKey buyer key.
    /// A saved lot is not public until a Vectarr admin publishes it.
    /// </summary>
    [ApiController]
    [Authorize(Policy = BidLotRoutes.BuyerPolicy)]
    [EnableRateLimiting(BidLotRoutes.RateLimitPolicy)]
    [Route(BidLotRoutes.Lots)]
    public class BidLotsController : ControllerBase
    {
        private readonly BidLotService _lots;
        private readonly PartQaService _qa;
        private readonly IUnitOfWork _unitOfWork;

        public BidLotsController(BidLotService lots, PartQaService qa, IUnitOfWork unitOfWork, IHttpContextAccessor httpContextAccessor)
        {
            _lots = lots;
            _qa = qa;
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

        /// <summary>Create a lot from a JSON manifest. Files can be uploaded afterward.</summary>
        [HttpPost]
        [RequestSizeLimit(BidLotLimits.MaxManifestBytes)]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            using var reader = new StreamReader(Request.Body, Encoding.UTF8);
            var json = await reader.ReadToEndAsync(cancellationToken);
            return await Submit(owner.IdentityId, json, "json", null, null, null, FormDefaults(), [], false, "POST /api/bid-lots", cancellationToken);
        }

        /// <summary>
        /// Zip of a manifest plus part files, or a manifest file plus loose files.
        /// dryRun=true validates and matches without saving.
        /// </summary>
        [HttpPost("bulk")]
        [RequestSizeLimit(BidLotLimits.MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = BidLotLimits.MaxUploadBytes)]
        public Task<IActionResult> Bulk(
            IFormFile? archive,
            IFormFile? manifest,
            [FromForm] List<IFormFile>? files,
            [FromQuery] bool dryRun,
            CancellationToken cancellationToken)
        {
            return BulkCore(archive, manifest, files, dryRun, cancellationToken);
        }

        /// <summary>Same body as bulk, always a dry run.</summary>
        [HttpPost("validate")]
        [RequestSizeLimit(BidLotLimits.MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = BidLotLimits.MaxUploadBytes)]
        public Task<IActionResult> Validate(
            IFormFile? archive,
            IFormFile? manifest,
            [FromForm] List<IFormFile>? files,
            CancellationToken cancellationToken)
        {
            return BulkCore(archive, manifest, files, dryRun: true, cancellationToken);
        }

        [HttpGet]
        public async Task<IActionResult> List([FromQuery] DateTime? updatedSince, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var (status, body, etag, notModified) = await _lots.ListPageAsync(
                owner.IdentityId, updatedSince, Request.Headers.IfNoneMatch.ToString(), page, pageSize, cancellationToken);
            Response.Headers.ETag = etag;
            Response.Headers.CacheControl = "private, no-cache";
            if (notModified)
            {
                return StatusCode(status);
            }

            return Ok(body);
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> Get(Guid id, [FromQuery] DateTime? updatedSince, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _lots.GetAsync(owner.IdentityId, id, Request.Headers.IfNoneMatch.ToString(), updatedSince, cancellationToken);
            if (!string.IsNullOrEmpty(result.ETag))
            {
                Response.Headers.ETag = result.ETag;
                Response.Headers.CacheControl = "private, no-cache";
            }

            if (result.NotModified)
            {
                return StatusCode(304);
            }

            if (result.Lot == null)
            {
                return NotFound();
            }

            return Ok(result.Lot);
        }

        [HttpPost("parts/{partId:guid}/bids")]
        public async Task<IActionResult> PlaceBid(Guid partId, [FromBody] ShopBidBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _lots.PlaceBidAsync(owner.IdentityId, ApiKeyId(), partId, body?.Amount, body?.Notes, cancellationToken, body?.LeadTimeDays ?? body?.LeadDays, body?.EstimatedShipping);
            if (result.Shop == null)
            {
                return StatusCode(result.StatusCode, result.Message == null ? null : new ApiMessage { Code = result.Code, Message = result.Message });
            }

            return StatusCode(result.StatusCode, new { code = result.Code, reviewStatus = result.Code == null ? "published" : "underReview", part = result.Shop });
        }

        [HttpPut("parts/{partId:guid}/bids/{bidId:guid}")]
        public async Task<IActionResult> UpdateBid(Guid partId, Guid bidId, [FromBody] ShopBidBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _lots.UpdateBidAsync(owner.IdentityId, ApiKeyId(), partId, bidId, body?.Amount, body?.LeadTimeDays ?? body?.LeadDays, body?.EstimatedShipping, body != null && body.EstimatedShippingSet, body?.Notes, cancellationToken);
            if (result.Shop == null)
            {
                return StatusCode(result.StatusCode, result.Message == null ? null : new ApiMessage { Code = result.Code, Message = result.Message });
            }

            return Ok(result.Shop);
        }

        [HttpPost("parts/{partId:guid}/bids/{bidId:guid}/withdraw")]
        public async Task<IActionResult> WithdrawBid(Guid partId, Guid bidId, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _lots.WithdrawBidAsync(owner.IdentityId, ApiKeyId(), partId, bidId, cancellationToken);
            if (result.Shop == null)
            {
                return StatusCode(result.StatusCode, result.Message == null ? null : new ApiMessage { Code = result.Code, Message = result.Message });
            }

            return Ok(result.Shop);
        }

        [HttpPost("parts/{partId:guid}/questions")]
        public async Task<IActionResult> Ask(Guid partId, [FromBody] QaBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _qa.AskAsync(partId, owner.IdentityId, _unitOfWork.Workshop?.Id, body?.Body, cancellationToken);
            return Qa(result);
        }

        [HttpPost("parts/{partId:guid}/questions/{questionId:guid}")]
        public async Task<IActionResult> EditQuestion(Guid partId, Guid questionId, [FromBody] QaBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _qa.EditQuestionAsync(partId, questionId, owner.IdentityId, body?.Body, cancellationToken);
            return Qa(result);
        }

        [HttpPost("parts/{partId:guid}/questions/{questionId:guid}/answer")]
        public async Task<IActionResult> Answer(Guid partId, Guid questionId, [FromBody] QaBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _qa.AnswerAsync(partId, questionId, owner.IdentityId, body?.Body, cancellationToken);
            return Qa(result);
        }

        [HttpPost("parts/{partId:guid}/questions/{questionId:guid}/report")]
        public async Task<IActionResult> Report(Guid partId, Guid questionId, CancellationToken cancellationToken)
        {
            var result = await _qa.ReportAsync(partId, questionId, cancellationToken);
            return result.StatusCode == 204 ? NoContent() : StatusCode(result.StatusCode, result.Message == null ? null : new ApiMessage { Message = result.Message });
        }

        /// <summary>Sets or clears the lot bid deadline. A date without a time means the end of that UTC day. Null clears it.</summary>
        [HttpPost("{id:guid}/deadline")]
        public async Task<IActionResult> Deadline(Guid id, [FromBody] BidDeadlineBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            if (!Vectarr.Palooza.Classes.Jobs.BidDeadline.TryParse(body?.BidDeadline, out var utc, out var error))
            {
                return BadRequest(new ApiMessage { Message = error! });
            }

            var result = await _lots.SetDeadlineAsync(owner.IdentityId, id, utc, cancellationToken);
            return result.Lot == null ? NotFound() : Ok(result.Lot);
        }

        [HttpPost("{id:guid}/parts/{partId:guid}/bids/{bidId:guid}/decline")]
        public async Task<IActionResult> DeclineBid(Guid id, Guid partId, Guid bidId, [FromBody] DeclineBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _lots.DeclineBidAsync(owner.IdentityId, id, partId, bidId, body?.Reason, cancellationToken);
            return result.Lot == null ? StatusCode(result.StatusCode, result.Message == null ? null : new ApiMessage { Message = result.Message }) : Ok(result.Lot);
        }

        [HttpPost("{id:guid}/decline")]
        public async Task<IActionResult> DeclineLot(Guid id, [FromBody] DeclineBody? body, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _lots.DeclineLotAsync(owner.IdentityId, id, body?.Reason, cancellationToken);
            return result.Lot == null ? StatusCode(result.StatusCode, result.Message == null ? null : new ApiMessage { Message = result.Message }) : Ok(result.Lot);
        }

        [HttpPost("{id:guid}/parts/{partId:guid}/bids/{bidId:guid}/accept")]
        public async Task<IActionResult> AcceptBid(Guid id, Guid partId, Guid bidId, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _lots.AcceptBidAsync(owner.IdentityId, id, partId, bidId, cancellationToken);
            return result.Lot == null ? NotFound() : Ok(result.Lot);
        }

        [HttpPost("{id:guid}/cancel")]
        public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            var result = await _lots.CancelAsync(owner.IdentityId, id, cancellationToken);
            return result.Lot == null ? NotFound() : Ok(result.Lot);
        }

        [HttpGet("/" + BidLotRoutes.TemplateCsv)]
        [AllowAnonymous]
        public IActionResult TemplateCsv()
        {
            return File(Encoding.UTF8.GetBytes(BidLotManifestTemplate.Csv), "text/csv", "manifest.sample.csv");
        }

        [HttpGet("/" + BidLotRoutes.TemplateJson)]
        [AllowAnonymous]
        public IActionResult TemplateJson()
        {
            return File(Encoding.UTF8.GetBytes(BidLotManifestTemplate.Json), "application/json", "manifest.sample.json");
        }

        private async Task<IActionResult> BulkCore(
            IFormFile? archive,
            IFormFile? manifest,
            List<IFormFile>? files,
            bool dryRun,
            CancellationToken cancellationToken)
        {
            var owner = Owner();
            if (owner.Error != null)
            {
                return owner.Error;
            }

            if (archive != null && (manifest != null || (files != null && files.Count > 0)))
            {
                return BadRequest(new ApiMessage { Message = "Send either a zip archive or a manifest plus files." });
            }

            if (archive == null && manifest == null)
            {
                return BadRequest(new ApiMessage { Message = "A zip archive or a manifest file is required." });
            }

            if (archive != null)
            {
                return await SubmitZip(owner.IdentityId, archive, dryRun, cancellationToken);
            }

            var manifestText = await ReadFormFile(manifest!, cancellationToken);
            var uploads = new List<BidLotSubmitFile>();
            foreach (var file in files ?? [])
            {
                uploads.Add(await BufferFile(file.FileName, file.OpenReadStream(), cancellationToken));
            }

            var format = Path.GetExtension(manifest!.FileName).TrimStart('.').ToLowerInvariant();
            return await Submit(owner.IdentityId, manifestText, format, null, null, null, FormDefaults(), uploads, dryRun, "POST /api/bid-lots/bulk", cancellationToken);
        }

        private async Task<IActionResult> SubmitZip(int identityId, IFormFile archive, bool dryRun, CancellationToken cancellationToken)
        {
            var temp = Path.Combine(Path.GetTempPath(), "vectarr-bid-lot-" + Guid.NewGuid().ToString("N") + ".zip");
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

                if (inspection.Issues.Exists(issue => issue.Severity == BidLotIssueSeverity.Error) && inspection.ManifestText == null)
                {
                    return UnprocessableEntity(new BidLotBulkResult
                    {
                        Valid = false,
                        DryRun = dryRun,
                        Issues = inspection.Issues,
                        Summary = new BidLotBulkSummary { ErrorCount = inspection.Issues.Count }
                    });
                }

                var uploads = inspection.Files.Select(file => new BidLotSubmitFile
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

                return await Submit(
                    identityId,
                    inspection.ManifestText,
                    inspection.ManifestFormat,
                    inspection.LotsCatalogText,
                    inspection.LotJsonText,
                    inspection.AlternateManifestText,
                    FormDefaults(),
                    uploads,
                    dryRun,
                    "POST /api/bid-lots/bulk",
                    cancellationToken);
            }
            finally
            {
                if (System.IO.File.Exists(temp))
                {
                    System.IO.File.Delete(temp);
                }
            }
        }

        private async Task<IActionResult> Submit(
            int identityId,
            string? manifestText,
            string? format,
            string? catalog,
            string? lotJson,
            string? alternateManifest,
            BidLotManifestDocument defaults,
            IReadOnlyList<BidLotSubmitFile> files,
            bool dryRun,
            string route,
            CancellationToken cancellationToken)
        {
            if (!IdempotencyRules.TryNormalizeKey(Request.Headers[IdempotencyRules.HeaderName].ToString(), out var key, out var keyError))
            {
                return BadRequest(new ApiMessage { Message = keyError! });
            }

            var result = await _lots.SubmitAsync(new BidLotSubmitRequest
            {
                OwnerIdentityId = identityId,
                DryRun = dryRun,
                IdempotencyKey = key,
                Route = route,
                ManifestText = manifestText,
                ManifestFormat = format,
                CatalogText = catalog,
                LotJsonText = lotJson,
                AlternateManifestText = alternateManifest,
                FormDefaults = defaults,
                Files = files
            }, cancellationToken);

            if (result.Message != null && result.Bulk == null)
            {
                return StatusCode(result.StatusCode, new ApiMessage { Code = result.Code, Message = result.Message });
            }

            return StatusCode(result.StatusCode, result.Bulk);
        }

        private BidLotManifestDocument FormDefaults()
        {
            if (!Request.HasFormContentType)
            {
                return new BidLotManifestDocument();
            }

            string? Value(string name)
            {
                return Request.Form.TryGetValue(name, out var value) ? BidLotManifestParser.Clean(value.ToString()) : null;
            }

            return new BidLotManifestDocument
            {
                Name = Value("name"),
                Notes = Value("notes"),
                ClientReference = Value("clientReference") ?? Value("lot_id"),
                ShipTo = new BidLotShipTo
                {
                    City = Value("city") ?? Value("ship_to_city"),
                    State = Value("state") ?? Value("ship_to_state"),
                    PostalCode = Value("postalCode") ?? Value("ship_to_postal"),
                    Country = Value("country") ?? Value("ship_to_country")
                }
            };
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

        private static async Task<string> ReadFormFile(IFormFile file, CancellationToken cancellationToken)
        {
            using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        private static async Task<BidLotSubmitFile> BufferFile(string fileName, Stream content, CancellationToken cancellationToken)
        {
            var memory = new MemoryStream();
            await content.CopyToAsync(memory, cancellationToken);
            var bytes = memory.ToArray();
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var path = BidLotManifestParser.SafeRelativePath(fileName) ?? fileName;
            return new BidLotSubmitFile
            {
                RelativePath = path,
                Length = bytes.Length,
                Sha256 = hash,
                Open = () => new MemoryStream(bytes, writable: false)
            };
        }

        public sealed class DeclineBody
        {
            public string? Reason { get; set; }
        }

        public sealed class BidDeadlineBody
        {
            public string? BidDeadline { get; set; }
        }

        public sealed class QaBody
        {
            public string? Body { get; set; }
        }

        public sealed class ShopBidBody
        {
            public decimal? Amount { get; set; }
            public string? Notes { get; set; }
            public int? LeadTimeDays { get; set; }
            public int? LeadDays { get; set; }
            private decimal? _estimatedShipping;
            /// <summary>Estimated shipping. Display only. Not added to amount.</summary>
            public decimal? EstimatedShipping
            {
                get => _estimatedShipping;
                set
                {
                    _estimatedShipping = value;
                    EstimatedShippingSet = true;
                }
            }
            public bool EstimatedShippingSet { get; private set; }
        }

        private IActionResult Qa(PartQaResult result)
        {
            if (result.Message != null && result.Question == null)
            {
                return StatusCode(result.StatusCode, new ApiMessage { Code = result.Code, Message = result.Message });
            }

            return StatusCode(result.StatusCode, result.Question);
        }
    }
}
