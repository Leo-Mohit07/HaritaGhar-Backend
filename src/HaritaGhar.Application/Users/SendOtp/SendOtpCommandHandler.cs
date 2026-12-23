using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Notifications;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Application.Users.SendOtp;

internal sealed class SendOtpCommandHandler(
    IUserRepository userRepository,
    IOtpRequestRepository otpRequestRepository,
    IOtpGenerator otpGenerator,
    IOtpSender otpSender,
    IUnitOfWork unitOfWork,
    IOptions<OtpOptions> otpOptions,
    TimeProvider timeProvider)
    : ICommandHandler<SendOtpCommand, SendOtpResponse>
{
    public async Task<Result<SendOtpResponse>> Handle(SendOtpCommand command, CancellationToken cancellationToken)
    {
        var options = otpOptions.Value;
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var phone = PhoneNumber.Create(command.PhoneNumber).Value;

        // Each OTP costs us a paid WhatsApp or SMS message, so a per-number limit protects both the
        // bill and the person on the other end from being spammed.
        var recentRequests = await otpRequestRepository.CountSinceAsync(phone, nowUtc.AddMinutes(-options.WindowMinutes), cancellationToken);
        if (recentRequests >= options.MaxRequestsPerWindow)
        {
            return UserErrors.OtpRateLimitExceeded;
        }

        // Refusing early means a suspended account never receives a code it cannot use.
        var existingUser = await userRepository.GetByPhoneAsync(phone, cancellationToken);
        if (existingUser is not null)
        {
            var canSignIn = existingUser.EnsureCanSignIn();
            if (canSignIn.IsFailure)
            {
                return canSignIn.Error;
            }
        }

        var purpose = existingUser is null ? OtpPurpose.Registration : OtpPurpose.Login;
        var channel = command.Channel ?? options.DefaultChannel;
        var code = otpGenerator.Generate();

        var otpRequest = OtpRequest.Create(phone, code, options.Pepper, purpose, channel, command.IpAddress, nowUtc);
        otpRequestRepository.Add(otpRequest);

        // Saved before sending so the attempt counts toward the rate limit even if delivery fails.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var delivery = await otpSender.SendAsync(phone, code, channel, cancellationToken);
        if (delivery.IsFailure)
        {
            return delivery.Error;
        }

        return new SendOtpResponse(otpRequest.Id, phone.Masked(), delivery.Value.ToString(), (int)OtpRequest.Lifetime.TotalSeconds);
    }
}
