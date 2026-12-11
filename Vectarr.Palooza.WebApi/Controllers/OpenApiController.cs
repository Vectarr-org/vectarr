using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Writers;
using Swashbuckle.AspNetCore.Swagger;

namespace Vectarr.Palooza.WebApi.Controllers
{
    /// <summary>
    /// Stable OpenAPI URL on the API host. vectarr.com/openapi.json is the Angular app, not this document.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    public class OpenApiController : ControllerBase
    {
        private readonly ISwaggerProvider _swagger;

        public OpenApiController(ISwaggerProvider swagger)
        {
            _swagger = swagger;
        }

        [HttpGet("/openapi.json")]
        public IActionResult Get()
        {
            var document = _swagger.GetSwagger("v1");
            using var writer = new StringWriter();
            var jsonWriter = new OpenApiJsonWriter(writer);
            document.SerializeAsV3(jsonWriter);
            return Content(writer.ToString(), "application/json");
        }
    }
}
