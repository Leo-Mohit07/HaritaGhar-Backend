using System.Net.Http.Headers;
using System.Net.Http.Json;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Notifications;

// Sends the code using a WhatsApp authentication template. The code is passed twice: once for the
// message body and once for the "copy code" button, which is how Meta's authentication templates work.
internal sealed class WhatsAppOtpSender(HttpClient httpClient, IOptions<WhatsAppOptions> options, ILogger<WhatsAppOtpSender> logger)
{
    public async Task<Result> SendAsync(PhoneNumber phoneNumber, string code, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        var payload = new
        {
            messaging_product = "whatsapp",
            to = phoneNumber.WithoutPlus(),
            type = "template",
            template = new
            {
                name = settings.OtpTemplateName,
                language = new { code = settings.OtpTemplateLanguage },
                components = new object[]
                {
                    new { type = "body", parameters = new[] { new { type = "text", text = code } } },
                    new { type = "button", sub_type = "url", index = "0", parameters = new[] { new { type = "text", text = code } } }
                }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{settings.ApiBaseUrl.TrimEnd('/')}/{settings.ApiVersion}/{settings.PhoneNumberId}/messages")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiToken);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return Result.Success();
            }

            // Meta's error body explains template or number problems; log it, but never the code itself.
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogError(
                "WhatsApp OTP to {Phone} failed with {StatusCode}: {Body}",
                phoneNumber.Masked(),
                (int)response.StatusCode,
                body.Length > 1000 ? body[..1000] : body);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(exception, "WhatsApp OTP to {Phone} could not be sent", phoneNumber.Masked());
        }

        return UserErrors.OtpDeliveryFailed;
    }
}
