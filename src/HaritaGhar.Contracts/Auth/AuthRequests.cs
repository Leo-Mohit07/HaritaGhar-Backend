namespace HaritaGhar.Contracts.Auth;

// Request bodies for the auth endpoints. Kept separate from Application commands so server-side
// values such as the caller's IP address can never be supplied by the client.
// Enum-like fields are strings to keep this project free of Domain references; the API maps them and
// FluentValidation rejects anything unknown.

public sealed record SendOtpRequest(string PhoneNumber, string? Channel);

public sealed record VerifyOtpRequest(
    Guid OtpRequestId,
    string Code,
    string Role,
    string DeviceFingerprint,
    string Platform,
    string? PushToken,
    string? AppVersion);

public sealed record RefreshSessionRequest(string RefreshToken, string DeviceFingerprint);

public sealed record LogoutRequest(string? RefreshToken, bool AllDevices);

// Code comes from the authenticator app, or is one of the recovery codes.
public sealed record AdminLoginRequest(string Email, string Password, string? Code, string DeviceFingerprint);

public sealed record ChangeStaffPasswordRequest(string Email, string CurrentPassword, string NewPassword, string? Code);

public sealed record SetUpMfaRequest(string Email, string Password);

public sealed record SuspendUserRequest(string Reason);
