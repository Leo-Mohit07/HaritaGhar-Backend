using System.Net;
using FluentValidation;

namespace HaritaGhar.API.Infrastructure;

// How the API faces the network: which websites may call it, which proxies it believes, and how fast one
// caller may go.
internal sealed class NetworkOptions
{
    public const string SectionName = "Network";

    // Exact origins of our own websites, for example https://admin.haritaghar.in. Mobile apps do not need this.
    public string[] AllowedOrigins { get; set; } = [];

    // Addresses or ranges (10.0.0.0/8) of the gateway or load balancer. Without them every user behind the
    // proxy looks like one address and shares one request limit.
    public string[] TrustedProxies { get; set; } = [];

    public int RequestsPerMinutePerUser { get; set; } = 300;

    // Higher than it looks like it needs to be: Indian mobile networks put many phones behind one address.
    public int RequestsPerMinutePerAddress { get; set; } = 600;
}

internal sealed class NetworkOptionsValidator : AbstractValidator<NetworkOptions>
{
    public NetworkOptionsValidator()
    {
        RuleForEach(options => options.AllowedOrigins).Must(IsOrigin)
            .WithMessage("Network:AllowedOrigins must be full origins such as https://admin.example.com, without a path or a trailing slash. Only localhost may use http.");
        RuleForEach(options => options.TrustedProxies).Must(proxy => IPAddress.TryParse(proxy, out _) || IPNetwork.TryParse(proxy, out _))
            .WithMessage("Network:TrustedProxies must be IP addresses or ranges such as 10.0.0.0/8.");
        RuleFor(options => options.RequestsPerMinutePerUser).InclusiveBetween(10, 100_000);
        RuleFor(options => options.RequestsPerMinutePerAddress).InclusiveBetween(10, 100_000);
    }

    // A wildcard fails here too, on purpose: it would open the admin endpoints to every website.
    private static bool IsOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && uri.GetLeftPart(UriPartial.Authority) == origin
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));
}
