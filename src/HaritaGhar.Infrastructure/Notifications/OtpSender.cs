using HaritaGhar.Application.Abstractions.Notifications;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Notifications;

// Tries the requested channel first and the other configured channel second, so a WhatsApp outage does
// not stop people from signing in. In Development, with no provider configured, the code is written to
// the log so the apps can be built without real accounts. That fallback is impossible outside Development.
internal sealed class OtpSender(
    WhatsAppOtpSender whatsAppSender,
    StartMessagingSmsSender smsSender,
    IOptions<WhatsAppOptions> whatsAppOptions,
    IOptions<StartMessagingOptions> smsOptions,
    IHostEnvironment environment,
    ILogger<OtpSender> logger)
    : IOtpSender
{
    private static readonly Error NoChannelConfigured =
        Error.Failure("Auth.OtpChannelUnavailable", "OTP delivery is not available right now.");

    public async Task<Result<OtpChannel>> SendAsync(PhoneNumber phoneNumber, string code, OtpChannel channel, CancellationToken cancellationToken = default)
    {
        OtpChannel[] order = channel == OtpChannel.Sms ? [OtpChannel.Sms, OtpChannel.WhatsApp] : [OtpChannel.WhatsApp, OtpChannel.Sms];
        var attempted = false;

        foreach (var candidate in order)
        {
            if (!IsConfigured(candidate))
            {
                continue;
            }

            attempted = true;
            var result = candidate == OtpChannel.WhatsApp
                ? await whatsAppSender.SendAsync(phoneNumber, code, cancellationToken)
                : await smsSender.SendAsync(phoneNumber, code, cancellationToken);

            if (result.IsSuccess)
            {
                if (candidate != channel)
                {
                    logger.LogWarning("OTP for {Phone} fell back from {Requested} to {Used}", phoneNumber.Masked(), channel, candidate);
                }

                return candidate;
            }
        }

        if (!attempted && environment.IsDevelopment())
        {
            logger.LogWarning("Development OTP for {Phone} via {Channel}: {Code}", phoneNumber.Masked(), channel, code);
            return channel;
        }

        if (!attempted)
        {
            logger.LogError("No OTP provider is configured; set WhatsApp or Sms:StartMessaging settings");
            return NoChannelConfigured;
        }

        return UserErrors.OtpDeliveryFailed;
    }

    private bool IsConfigured(OtpChannel channel) =>
        channel == OtpChannel.WhatsApp ? whatsAppOptions.Value.IsConfigured : smsOptions.Value.IsConfigured;
}
