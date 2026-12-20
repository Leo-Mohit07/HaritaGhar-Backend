using FluentValidation;
using HaritaGhar.Application.Users.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.VerifyOtp;

internal sealed class VerifyOtpCommandValidator : AbstractValidator<VerifyOtpCommand>
{
    public VerifyOtpCommandValidator()
    {
        RuleFor(command => command.OtpRequestId).NotEmpty();
        RuleFor(command => command.Code).NotEmpty().Length(OtpRequest.CodeLength).Matches("^[0-9]+$")
            .WithMessage($"OTP must be {OtpRequest.CodeLength} digits.");
        RuleFor(command => command.Role).Must(role => role is UserRole.Customer or UserRole.Partner)
            .WithMessage("Role must be Customer or Partner.");
        RuleFor(command => command.DeviceFingerprint).ValidDeviceFingerprint();
        RuleFor(command => command.Platform).IsInEnum();
        RuleFor(command => command.PushToken).MaximumLength(500);
        RuleFor(command => command.AppVersion).MaximumLength(50);
    }
}
