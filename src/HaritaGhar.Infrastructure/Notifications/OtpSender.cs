using HaritaGhar.Application.Abstractions.Notifications;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Notifications;

// Picks the delivery channel. In Development, when WhatsApp is not configured, the code is written to
// the log so the mobile and admin apps can be built without a Meta account. That fallback is
// deliberately impossible outside Development, where a missing provider fails the request instead.
internal sealed class OtpSender(
    WhatsAppOtpSender whatsAppSender,
    IOptions<WhatsAppOptions> whatsAppOptions,
    IHostEnvironment environment,
    ILogger<OtpSender> logger)
    : IOtpSender
{
    private static readonly Error ChannelNotConfigured =
        Error.Failure("Auth.OtpChannelUnavailable", "This OTP delivery method is not available right now.");

    public Task<Result> SendAsync(PhoneNumber phoneNumber, string code, OtpChannel channel, CancellationToken cancellationToken = default)
    {
        if (channel == OtpChannel.WhatsApp && whatsAppOptions.Value.IsConfigured)
        {
            return whatsAppSender.SendAsync(phoneNumber, code, cancellationToken);
        }

        if (environment.IsDevelopment())
        {
            logger.LogWarning("Development OTP for {Phone} via {Channel}: {Code}", phoneNumber.Masked(), channel, code);
            return Task.FromResult(Result.Success());
        }

        // SMS is modelled but has no provider yet; ZigoNow's StartMessaging client can be ported here.
        logger.LogError("No OTP provider is configured for channel {Channel}", channel);
        return Task.FromResult(Result.Failure(ChannelNotConfigured));
    }
}
