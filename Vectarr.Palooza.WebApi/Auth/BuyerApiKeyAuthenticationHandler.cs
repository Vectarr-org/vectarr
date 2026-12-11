using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.Classes.BidLots;

namespace Vectarr.Palooza.WebApi.Auth
{
    public sealed class BuyerApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SchemeName = "BuyerApiKey";
        private readonly BuyerApiKeyService _keys;

        public BuyerApiKeyAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            BuyerApiKeyService keys)
            : base(options, logger, encoder)
        {
            _keys = keys;
        }

        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var presented = BuyerApiKeyCodec.TryRead(
                Request.Headers[BuyerApiKeyCodec.HeaderName].ToString(),
                Request.Headers.Authorization.ToString(),
                out var secret,
                out var error);
            if (!presented)
            {
                return AuthenticateResult.NoResult();
            }

            if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(secret))
            {
                return AuthenticateResult.Fail(error ?? "API key is invalid.");
            }

            var principal = await _keys.AuthenticateAsync(secret, Context.RequestAborted);
            if (principal == null)
            {
                return AuthenticateResult.Fail("API key is invalid or revoked.");
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, principal.Email),
                new("sub", principal.Email),
                new("Id", principal.UserId.ToString()),
                new("identity_id", principal.IdentityId.ToString()),
                new("api_key_id", principal.KeyId.ToString("D")),
                new("auth_method", "api_key")
            };
            if (principal.Banned)
            {
                claims.Add(new Claim("error_code", OffPlatformContactPolicy.BannedCode));
            }
            var identity = new ClaimsIdentity(claims, SchemeName);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
        }
    }
}
