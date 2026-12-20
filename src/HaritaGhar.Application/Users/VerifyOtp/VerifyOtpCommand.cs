using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Users.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.VerifyOtp;

// Role is only used when this phone number has never signed in before. Returning users keep the role
// they registered with, so the app cannot switch someone from Customer to Partner by sending a field.
public sealed record VerifyOtpCommand(
    Guid OtpRequestId,
    string Code,
    UserRole Role,
    string DeviceFingerprint,
    DevicePlatform Platform,
    string? PushToken,
    string? AppVersion,
    string IpAddress) : ICommand<AuthTokenResponse>;
