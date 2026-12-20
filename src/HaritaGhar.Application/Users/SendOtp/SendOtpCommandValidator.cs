using FluentValidation;
using HaritaGhar.Application.Users.Common;

namespace HaritaGhar.Application.Users.SendOtp;

internal sealed class SendOtpCommandValidator : AbstractValidator<SendOtpCommand>
{
    public SendOtpCommandValidator()
    {
        RuleFor(command => command.PhoneNumber).ValidPhoneNumber();
        RuleFor(command => command.Channel).IsInEnum().When(command => command.Channel.HasValue);
    }
}
