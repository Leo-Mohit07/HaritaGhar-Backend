using System.Net.Http.Json;
using System.Text.Json.Serialization;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Notifications;

// SMS OTP delivery through StartMessaging, ported from ZigoNow's integration (code only; HaritaGhar
// needs its own account and API key). Used when a user picks SMS, or as the fallback when WhatsApp fails.
public sealed class StartMessagingOptions
{
    public const string SectionName = "Sms:StartMessaging";

    public string BaseUrl { get; set; } = "https://api.startmessaging.com";

    public string ApiKey { get; set; } = string.Empty;

    // DLT-registered template id. Indian telecom rules reject OTP SMS that do not use one.
    public string OtpTemplateId { get; set; } = string.Empty;

    public string AppName { get; set; } = "HaritaGhar";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(OtpTemplateId);
}

internal sealed class StartMessagingSmsSender(HttpClient httpClient, IOptions<StartMessagingOptions> options, ILogger<StartMessagingSmsSender> logger)
{
    public async Task<Result> SendAsync(PhoneNumber phoneNumber, string code, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{settings.BaseUrl.TrimEnd('/')}/otp/send")
        {
            Content = JsonContent.Create(new SendOtpBody(
                phoneNumber.Value,
                settings.OtpTemplateId,
                new Dictionary<string, string> { ["otp"] = code, ["appName"] = settings.AppName }))
        };
        request.Headers.Add("X-API-Key", settings.ApiKey);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            var envelope = await response.Content.ReadFromJsonAsync<Envelope>(cancellationToken);

            if (response.IsSuccessStatusCode && envelope is { Success: true })
            {
                logger.LogInformation("SMS OTP sent to {Phone}, request {RequestId}", phoneNumber.Masked(), envelope.RequestId);
                return Result.Success();
            }

            logger.LogError(
                "SMS OTP to {Phone} failed with {StatusCode}: {Reason}",
                phoneNumber.Masked(),
                (int)response.StatusCode,
                envelope?.Message ?? envelope?.Error ?? "no response body");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogError(exception, "SMS OTP to {Phone} could not be sent", phoneNumber.Masked());
        }

        return UserErrors.OtpDeliveryFailed;
    }

    private sealed record SendOtpBody(
        [property: JsonPropertyName("phoneNumber")] string PhoneNumber,
        [property: JsonPropertyName("templateId")] string TemplateId,
        [property: JsonPropertyName("variables")] Dictionary<string, string> Variables);

    private sealed record Envelope(
        [property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("requestId")] string? RequestId,
        [property: JsonPropertyName("message")] string? Message,
        [property: JsonPropertyName("error")] string? Error);
}
