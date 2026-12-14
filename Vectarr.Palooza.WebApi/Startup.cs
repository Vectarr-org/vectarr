using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vectarr.Palooza.Context;
using Vectarr.Palooza.DataAccess;
using Vectarr.Palooza.Classes.Api;
using Vectarr.Palooza.Classes.Fees;
using Vectarr.Palooza.Exceptions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Net.Http;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Vectarr.Palooza.Model;
using Vectarr.Palooza.ApiBusiness.IServices.IUserServices;
using Vectarr.Palooza.ApiBusiness.Services.UserServices;
using Vectarr.Palooza.ApiBusiness.IServices.IWebSenders;
using Vectarr.Palooza.ApiBusiness.Services.WebSenders;
using Vectarr.Palooza.ApiBusiness.IServices;
using Vectarr.Palooza.ApiBusiness.Services.ImageServices;
using Microsoft.OpenApi.Models;
using Vectarr.Palooza.ApiBusiness.Emailing;
using Microsoft.Extensions.Configuration;
using Hangfire;
using Hangfire.PostgreSql;
using Vectarr.Palooza.ApiBusiness.Services.BlogServices;
using Vectarr.Palooza.ApiBusiness.Services.QuoteRequestServices;
using Vectarr.Palooza.ApiBusiness.Services.BillingServices;
using Vectarr.Palooza.ApiBusiness.Services.Metrics;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using Vectarr.Palooza.ApiBusiness.Services.BidLotServices;
using Vectarr.Palooza.ApiBusiness.Services.BuyerProjectServices;
using Vectarr.Palooza.ApiBusiness.Services.Projects;
using Vectarr.Palooza.Classes.BidLots;
using Vectarr.Palooza.Classes.Projects;
using Microsoft.Extensions.Options;
using Vectarr.Palooza.WebApi.Auth;

namespace Vectarr.Palooza.WebApi
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            var jwtTokenConfig = Configuration.GetSection("JwtConfig").Get<JwtConfig>();
            services.AddSingleton(jwtTokenConfig);

            services.AddDbContext<VectarrPostgresDBContext>(options =>
            options.UseNpgsql(Configuration.GetConnectionString("ProdDefaultConnection")));

            //services.AddDbContext<VectarrDbContext>(options =>
            //   options.UseSqlServer(Configuration.GetConnectionString("ProdDefaultConnection")));

            services.Configure<IdentityOptions>(options =>
            {
                // Default Password settings.
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequiredLength = 6;
                options.Password.RequiredUniqueChars = 0;
                options.SignIn.RequireConfirmedEmail = true;
            });

            services.AddMvcCore()
              .AddAuthorization();

            services.AddControllers(options =>
            {
                options.Filters.Add<ErrorValidationExceptionFilter>();
            });

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                var key = Encoding.ASCII.GetBytes(Configuration["JwtConfig:Secret"]);

                jwt.SaveToken = true;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    // set clockskew to zero so tokens expire exactly at token expiration time (instead of 5 minutes later)
                    ClockSkew = TimeSpan.Zero
                };
            })
            .AddScheme<AuthenticationSchemeOptions, BuyerApiKeyAuthenticationHandler>(BuyerApiKeyAuthenticationHandler.SchemeName, null);

            services.AddAuthorization(options =>
            {
                options.AddPolicy(BidLotRoutes.BuyerPolicy, policy =>
                {
                    policy.AddAuthenticationSchemes(BuyerApiKeyAuthenticationHandler.SchemeName, JwtBearerDefaults.AuthenticationScheme);
                    policy.RequireAuthenticatedUser();
                });
            });

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (context, token) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    {
                        context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                    }

                    context.HttpContext.Response.ContentType = "application/json";
                    await context.HttpContext.Response.WriteAsync(
                        "{\"message\":\"Too many requests. Retry after the Retry-After header.\"}",
                        token);
                };
                options.AddPolicy(BidLotRoutes.RateLimitPolicy, httpContext =>
                {
                    var apiKey = httpContext.Request.Headers[BuyerApiKeyCodec.HeaderName].ToString();
                    var partition = !string.IsNullOrWhiteSpace(apiKey)
                        ? "key:" + BuyerApiKeyCodec.Hash(apiKey)
                        : "user:" + (httpContext.User.FindFirst("identity_id")?.Value
                            ?? httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                            ?? httpContext.Connection.RemoteIpAddress?.ToString()
                            ?? "anonymous");
                    return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = BidLotLimits.RateLimitPermit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    });
                });
            });


            services.AddSingleton<IJwtTokenService, JwtTokenService>();
            //services.AddHostedService<StatusUpdateService>();
            services.AddSingleton<IWebRequestSender, WebRequestSender>();
            services.AddSingleton<IEmailSender, Smtp2GoEmailSender>();

            services.TryAddSingleton<IHttpContextAccessor, HttpContextAccessor>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IFileManager, LocalStorageManager>();
            services.AddScoped<IImageManager, ImageManager>();
            services.AddScoped<IVectarrAdminService, VectarrAdminService>();
            services.AddScoped<UserAuthenticationServices>();

            // Stripe: shared client/config and the signed in user's customer + saved cards
            services.AddScoped<StripeGateway>();
            services.AddScoped<StripeCustomerServices>();

            // Shop platform fee tiers. Not wired to a charge yet; see ShopPlatformFeeCalculator.
            services.Configure<ShopPlatformFeeOptions>(Configuration.GetSection(ShopPlatformFeeOptions.SectionName));

            // Instant quote requests (in-house Instant Quote tool + Stripe Payment Element)
            services.AddScoped<QuoteRequestNotificationServices>();
            services.AddScoped<QuoteRequestServices>();
            services.AddScoped<QuoteRequestPaymentServices>();

            // Cookie-free first-party funnel counters (daily aggregates only)
            services.AddScoped<SiteFunnelService>();

services.AddScoped<IBidLotFileStore, LocalBidLotFileStore>();
            services.AddScoped<ContactModerationService>();
            services.AddScoped<PartQaService>();
            services.AddScoped<BidLotService>();
            services.AddScoped<BidLotTransferService>();
            services.AddScoped<PackageUploadService>();
            services.AddScoped<BuyerApiKeyService>();
services.AddScoped<IWebhookDns, DnsWebhookResolver>();
            services.AddHttpClient<IWebhookHttpSender, HttpWebhookSender>()
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
            services.AddScoped<WebhookDispatcher>();
            services.AddScoped<IBidLotNotifier>(sp => sp.GetRequiredService<WebhookDispatcher>());
            services.AddScoped<BuyerWebhookService>();
            services.AddScoped<BidReceivedMailer>();
            services.AddHostedService<BidNotificationWorker>();
            services.Configure<ProjectOrderOptions>(Configuration.GetSection(ProjectOrderOptions.SectionName));
            services.AddScoped(sp => sp.GetRequiredService<IOptions<ProjectOrderOptions>>().Value);
            services.Configure<BuyerMarkupOptions>(Configuration.GetSection(BuyerMarkupOptions.SectionName));
            services.AddScoped(sp => sp.GetRequiredService<IOptions<BuyerMarkupOptions>>().Value);
            services.AddScoped<IProjectInvoiceClient, StripeProjectInvoiceClient>();
            services.AddScoped(sp => new BuyerProjectOrderService(
                sp.GetRequiredService<VectarrPostgresDBContext>(),
                sp.GetRequiredService<IOptions<ProjectOrderOptions>>().Value,
                sp.GetRequiredService<IBidLotNotifier>(),
                sp.GetRequiredService<IProjectInvoiceClient>(),
                sp.GetRequiredService<IProjectBuyerCustomer>(),
                sp.GetRequiredService<StripeGateway>()));
            services.AddScoped<IProjectBuyerCustomer, StripeProjectBuyerCustomer>();
            services.AddScoped(sp => new BuyerProjectService(
                sp.GetRequiredService<VectarrPostgresDBContext>(),
                sp.GetRequiredService<IBidLotNotifier>(),
                sp.GetRequiredService<ProjectOrderOptions>(),
                sp.GetRequiredService<BuyerMarkupOptions>(),
                sp.GetRequiredService<BuyerProjectOrderService>()));

            // Customer project pages (admin BOM + anonymous share link)
            services.AddScoped<ProjectService>();

            services.AddDefaultIdentity<UserAccount>(options => options.SignIn.RequireConfirmedAccount = false)
             .AddRoles<Model.IdentityRole>()  // <-- Add this line to enable role support
             .AddEntityFrameworkStores<VectarrPostgresDBContext>();

            services.AddSwaggerGen();

            services.AddCors(options =>
            {
                // AllowAnyOrigin already includes the vectarr.com storefront
                // (https://vectarr.com and https://www.vectarr.com) and local Angular dev servers.
                // ETag is exposed so the public project page can poll with If-None-Match.
                options.AddPolicy("AllowAllOrigins",
                    builder =>
                    {
                        builder.AllowAnyOrigin()
                               .AllowAnyHeader()
                               .AllowAnyMethod()
.WithExposedHeaders("Content-Disposition", "ETag", "Retry-After");
                    });
            });

            // Hangfire
            services.AddHangfire(config => config
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UsePostgreSqlStorage(options =>
                    options.UseNpgsqlConnection(Configuration.GetConnectionString("LocalDefaultConnection"))));
            services.AddHangfireServer();

            // Blog Generator
            services.AddScoped<BlogGeneratorService>();

            services.AddSwaggerGen(c =>
            {
                // AdminProjectController (int id) and BuyerProjectAdminController (guid id) share GET api/admin/projects/{id}.
                // Routing tells them apart by id type, but OpenAPI cannot, so the document lists the first one.
                c.ResolveConflictingActions(descriptions => descriptions.First());
                c.SwaggerDoc("v1", new OpenApiInfo
                {
                    Title = "Vectarr",
                    Version = "v1",
                });
            });
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            app.UseCors("AllowAllOrigins");

            if (env.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
                app.UseDeveloperExceptionPage();
                app.UseCors("CorsPolicy");
            }

            //app.UseMiddleware<ApiKeyMiddleware>();

            app.UseSwagger();
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "Vectarr");
            });

            app.UseHttpsRedirection();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();
            app.UseRateLimiter();
            app.UseDeveloperExceptionPage();

            app.UseStaticFiles();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapHangfireDashboard();
            });

            // Schedule blog generation every 2 minutes (testing) — change to "0 6 * * *" for daily at 6AM UTC in production
            RecurringJob.AddOrUpdate<BlogGeneratorService>(
                "daily-blog-generator",
                service => service.GenerateDailyBlogs(),
                "0 9,21 * * *",
                new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
        }
    }
}