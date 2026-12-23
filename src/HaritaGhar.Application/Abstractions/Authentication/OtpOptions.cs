using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Abstractions.Authentication;

// OTP behaviour that operations may need to tune without a deploy, such as tightening the rate limit
// during an SMS pumping attack or switching the default channel if WhatsApp has an outage.
public sealed class OtpOptions
{
    public const string SectionName = "Otp";

    // Server-side secret mixed into every OTP hash. Rotating it invalidates codes that are in flight.
    public string Pepper { get; set; } = string.Empty;

    public OtpChannel DefaultChannel { get; set; } = OtpChannel.WhatsApp;

    public int MaxRequestsPerWindow { get; set; } = 3;

    public int WindowMinutes { get; set; } = 10;
}
