using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HaritaGhar.API.Infrastructure;

internal static class RateLimitPolicies
{
    // OTP endpoints cost money per call and are the first target of abuse, so they get a strict
    // per-IP limit on top of the per-phone-number limit enforced in the handler.
    public const string Otp = "otp";

    // Separate from OTP, so customers signing in from the same office cannot use up the staff's attempts.
    public const string StaffSignIn = "staff-sign-in";
}

internal static class RateLimiting
{
    private const int SignInAttemptsPerMinute = 10;

    public static IServiceCollection AddRequestLimits(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Same problem+json shape as every other error, so the app can show one consistent message.
            options.OnRejected = async (context, _) =>
            {
                var problemDetails = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetails.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "General.TooManyRequests",
                        Detail = "Too many requests. Please wait a minute and try again.",
                        Extensions = { ["code"] = "General.TooManyRequests" }
                    }
                });
            };

            options.AddPolicy(RateLimitPolicies.Otp, context => PerMinute($"otp:{ClientAddress(context)}", SignInAttemptsPerMinute));
            options.AddPolicy(RateLimitPolicies.StaffSignIn, context => PerMinute($"staff:{ClientAddress(context)}", SignInAttemptsPerMinute));

            // Applies to every endpoint, on top of the policies above.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var network = context.RequestServices.GetRequiredService<IOptions<NetworkOptions>>().Value;
                return context.User.FindFirstValue(JwtRegisteredClaimNames.Sub) is { } userId
                    ? PerMinute($"user:{userId}", network.RequestsPerMinutePerUser)
                    : PerMinute($"address:{ClientAddress(context)}", network.RequestsPerMinutePerAddress);
            });
        });

        return services;
    }

    private static RateLimitPartition<string> PerMinute(string key, int limit) => RateLimitPartition.GetFixedWindowLimiter(
        key, _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });

    // One IPv6 customer owns at least a /64, so limiting single addresses would let them pick a new one
    // for every request.
    internal static string ClientAddress(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? new IPAddress([.. address.GetAddressBytes()[..8], .. new byte[8]]).ToString()
            : address.ToString();
    }
}
