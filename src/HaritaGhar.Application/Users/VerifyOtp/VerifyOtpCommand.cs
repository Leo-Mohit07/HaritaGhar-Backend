using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Users.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.VerifyOtp;

// Role is only used when this phone number has never signed in before. Returning users get
// every role they already have. The other side is added by creating its profile, never by signing in, so
// opening the wrong screen cannot turn a customer into a seller.
public sealed record VerifyOtpCommand(
    Guid OtpRequestId,
    string Code,
    UserRole Role,
    string DeviceFingerprint,
    DevicePlatform Platform,
    string? PushToken,
    string? AppVersion,
    string IpAddress) : ICommand<AuthTokenResponse>;
