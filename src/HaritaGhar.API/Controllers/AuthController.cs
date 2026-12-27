using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Users.AdminLogin;
using HaritaGhar.Application.Users.Common;
using HaritaGhar.Application.Users.Devices;
using HaritaGhar.Application.Users.GetCurrentUser;
using HaritaGhar.Application.Users.Logout;
using HaritaGhar.Application.Users.RefreshSession;
using HaritaGhar.Application.Users.SendOtp;
using HaritaGhar.Application.Users.VerifyOtp;
using HaritaGhar.Contracts.Auth;
using HaritaGhar.Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/auth")]
public sealed class AuthController(ISender sender) : ApiControllerBase(sender)
{
    [HttpPost("otp/send")]
    [EnableRateLimiting(RateLimitPolicies.Otp)]
    [ProducesResponseType<SendOtpResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendOtp(SendOtpRequest request, CancellationToken cancellationToken)
    {
        // Channel is optional; an unrecognised value falls back to 0 and is rejected by validation.
        OtpChannel? channel = string.IsNullOrWhiteSpace(request.Channel) ? null : ParseEnum<OtpChannel>(request.Channel);
        return FromResult(await Sender.Send(new SendOtpCommand(request.PhoneNumber, channel, ClientIp), cancellationToken));
    }

    [HttpPost("otp/verify")]
    [EnableRateLimiting(RateLimitPolicies.Otp)]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyOtp(VerifyOtpRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(
            new VerifyOtpCommand(
                request.OtpRequestId,
                request.Code,
                ParseEnum<UserRole>(request.Role),
                request.DeviceFingerprint,
                ParseEnum<DevicePlatform>(request.Platform),
                request.PushToken,
                request.AppVersion,
                ClientIp),
            cancellationToken));

    [HttpPost("refresh")]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(RefreshSessionRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new RefreshSessionCommand(request.RefreshToken, request.DeviceFingerprint, ClientIp), cancellationToken));

    [HttpPost("admin/login")]
    [EnableRateLimiting(RateLimitPolicies.StaffSignIn)]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AdminLogin(AdminLoginRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new AdminLoginCommand(request.Email, request.Password, request.Code, request.DeviceFingerprint, ClientIp), cancellationToken));

    // Also how a new staff member replaces the temporary password they were given.
    [HttpPost("admin/password")]
    [EnableRateLimiting(RateLimitPolicies.StaffSignIn)]
    public async Task<IActionResult> ChangeStaffPassword(ChangeStaffPasswordRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(
            new ChangeStaffPasswordCommand(request.Email, request.CurrentPassword, request.NewPassword, request.Code, ClientIp), cancellationToken));

    // The first sign-in with a code from the app switches it on.
    [HttpPost("admin/mfa/setup")]
    [EnableRateLimiting(RateLimitPolicies.StaffSignIn)]
    [ProducesResponseType<MfaSetupResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetUpMfa(SetUpMfaRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SetUpMfaCommand(request.Email, request.Password, ClientIp), cancellationToken));

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(LogoutRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new LogoutCommand(request.RefreshToken, request.AllDevices), cancellationToken));

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetCurrentUserQuery(), cancellationToken));

    [Authorize]
    [HttpDelete("me/devices/{deviceId:guid}")]
    public async Task<IActionResult> DeactivateDevice(Guid deviceId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new DeactivateDeviceCommand(deviceId), cancellationToken));
}
