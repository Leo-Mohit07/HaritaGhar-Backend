using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Users;

public static class UserErrors
{
    public static readonly Error InvalidOtp = Error.Validation("Auth.InvalidOtp", "The OTP code is incorrect.");

    public static readonly Error OtpExpired = Error.Validation("Auth.OtpExpired", "This OTP has expired. Please request a new one.");

    public static readonly Error OtpMaxAttemptsExceeded =
        Error.Validation("Auth.OtpMaxAttemptsExceeded", "Too many wrong attempts. Please request a new OTP.");

    public static readonly Error OtpRequestNotFound = Error.NotFound("Auth.OtpRequestNotFound", "OTP request not found.");

    public static readonly Error OtpAlreadyUsed = Error.Conflict("Auth.OtpAlreadyUsed", "This OTP has already been used.");

    public static readonly Error OtpRateLimitExceeded =
        Error.TooManyRequests("Auth.OtpRateLimitExceeded", "Too many OTP requests. Please wait a few minutes and try again.");

    public static readonly Error OtpDeliveryFailed =
        Error.Failure("Auth.OtpDeliveryFailed", "We could not send the OTP right now. Please try again.");

    public static readonly Error InvalidCredentials = Error.Unauthorized("Auth.InvalidCredentials", "Email or password is incorrect.");

    public static readonly Error AccountSuspended =
        Error.Forbidden("Auth.AccountSuspended", "Your account has been suspended. Please contact support.");

    public static readonly Error AccountDeleted = Error.Forbidden("Auth.AccountDeleted", "This account no longer exists.");

    public static readonly Error AccountNotVerified = Error.Forbidden("Auth.AccountNotVerified", "Phone number has not been verified.");

    public static readonly Error RoleNotAllowedForPhoneSignUp =
        Error.Validation("Auth.InvalidRole", "Only Customer or Partner accounts can sign up with a phone number.");

    public static readonly Error RefreshTokenInvalid = Error.Unauthorized("Auth.RefreshTokenInvalid", "Invalid refresh token.");

    public static readonly Error RefreshTokenExpired = Error.Unauthorized("Auth.RefreshTokenExpired", "Session expired. Please sign in again.");

    public static readonly Error SuspiciousActivity =
        Error.Unauthorized("Auth.SuspiciousActivity", "Suspicious activity detected. All sessions were signed out. Please sign in again.");

    public static readonly Error DeviceNotFound = Error.NotFound("Auth.DeviceNotFound", "Device not found for this account.");

    public static readonly Error NotFound = Error.NotFound("Auth.UserNotFound", "User not found.");

    public static readonly Error NotSuspended = Error.Conflict("Auth.NotSuspended", "User is not suspended.");

    public static readonly Error EmailAlreadyRegistered = Error.Conflict("Auth.EmailAlreadyRegistered", "This email address is already registered.");
}
