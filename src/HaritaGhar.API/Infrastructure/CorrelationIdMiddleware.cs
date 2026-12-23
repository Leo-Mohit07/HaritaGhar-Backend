namespace HaritaGhar.API.Infrastructure;

// Gives every request an id that is echoed back to the client and attached to every log line, so a
// user reporting "order failed" can be matched to the exact server logs. An incoming id (from the
// gateway or the mobile app) is reused so one action can be traced across services.
internal sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();

        // Untrusted header: cap the length and characters so it cannot be used to flood or forge logs.
        var correlationId = !string.IsNullOrWhiteSpace(incoming) && incoming.Length <= MaxLength && incoming.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? incoming
            : Guid.CreateVersion7().ToString();

        context.TraceIdentifier = correlationId;
        context.Response.Headers[HeaderName] = correlationId;

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }
}
