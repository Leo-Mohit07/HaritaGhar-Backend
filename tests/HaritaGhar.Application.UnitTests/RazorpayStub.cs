using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace HaritaGhar.Application.UnitTests;

public sealed record StubRequest(string Method, string Path, string? Body, string? RefundKey, string? Authorization);

// Stands in for Razorpay below the HTTP client, so the tests cover the real JSON, headers and signatures.
public sealed class RazorpayStub : HttpMessageHandler
{
    public const string KeyId = "rzp_test_key";
    public const string KeySecret = "key-secret";
    public const string WebhookSecret = "webhook-secret";

    public List<StubRequest> Requests { get; } = [];

    public Func<StubRequest, (HttpStatusCode Status, string Body)> Respond { get; set; } = _ => (HttpStatusCode.OK, "{}");

    public static string Sign(string content, string secret) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(content)));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var seen = new StubRequest(
            request.Method.Method,
            request.RequestUri!.AbsolutePath,
            request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken),
            request.Headers.TryGetValues("X-Refund-Idempotency", out var keys) ? keys.Single() : null,
            request.Headers.Authorization?.ToString());
        Requests.Add(seen);

        var (status, body) = Respond(seen);
        return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}
