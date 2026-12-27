using Microsoft.AspNetCore.Authorization;
using System.Text.Json.Serialization;
using System.Net;
using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Domain.Users;
using HaritaGhar.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using HaritaGhar.Infrastructure.Persistence;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;
using System.Security.Claims;
using System.Text;

namespace HaritaGhar.API.Infrastructure;

internal static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddControllers()
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
            context.ProblemDetails.Extensions["correlationId"] = context.HttpContext.TraceIdentifier);
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        services.AddNetworkRules(configuration);
        services.AddJwtAuthentication();

        return services;
    }

    private static void AddNetworkRules(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IValidator<NetworkOptions>, NetworkOptionsValidator>();
        services.AddSingleton<IValidateOptions<NetworkOptions>, FluentValidateOptions<NetworkOptions>>();
        services.AddOptions<NetworkOptions>().Bind(configuration.GetSection(NetworkOptions.SectionName)).ValidateOnStart();

        services.AddRequestLimits();

        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<NetworkOptions>>((cors, network) => cors.AddDefaultPolicy(policy => policy
            .WithOrigins(network.Value.AllowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(CorrelationIdMiddleware.HeaderName, HeaderNames.ContentDisposition)
            // Saves the browser from asking permission again before every single admin request.
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

        // Behind the gateway or a load balancer the socket address is the proxy, not the user. The forwarded
        // header is only believed when it comes from a proxy we named; otherwise anyone could fake their address.
        services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<NetworkOptions>>((headers, network) =>
        {
            headers.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            // Follow the whole chain of trusted proxies and stop at the first address that is not one.
            headers.ForwardLimit = null;

            foreach (var proxy in network.Value.TrustedProxies)
            {
                if (IPAddress.TryParse(proxy, out var address))
                {
                    headers.KnownProxies.Add(address);
                }
                else
                {
                    headers.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(proxy));
                }
            }
        });
    }

    private static void AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Configured through options so the bearer handler uses the exact same validated JwtOptions that
        // issue the tokens, instead of reading configuration keys a second time.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var settings = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Secret)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = ClaimTypes.Role,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthorizationPolicies.Admin, policy => policy.RequireRole(nameof(UserRole.Admin), nameof(UserRole.SuperAdmin)))
            .AddPolicy(AuthorizationPolicies.SuperAdmin, policy => policy.RequireRole(nameof(UserRole.SuperAdmin)))
            .AddPolicy(AuthorizationPolicies.Customer, policy => policy.RequireRole(nameof(UserRole.Customer)))
            .AddPolicy(AuthorizationPolicies.Partner, policy => policy.RequireRole(nameof(UserRole.Partner)))
            .AddPolicy(AuthorizationPolicies.CustomerOrPartner, policy => policy.RequireRole(nameof(UserRole.Customer), nameof(UserRole.Partner)));
    }
}
