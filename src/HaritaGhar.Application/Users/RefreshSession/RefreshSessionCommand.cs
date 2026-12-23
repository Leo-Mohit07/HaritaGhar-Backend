using FluentValidation;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Users.Common;

namespace HaritaGhar.Application.Users.RefreshSession;

public sealed record RefreshSessionCommand(string RefreshToken, string DeviceFingerprint, string IpAddress) : ICommand<AuthTokenResponse>;

internal sealed class RefreshSessionCommandValidator : AbstractValidator<RefreshSessionCommand>
{
    public RefreshSessionCommandValidator()
    {
        RuleFor(command => command.RefreshToken).NotEmpty().MaximumLength(200);
        RuleFor(command => command.DeviceFingerprint).ValidDeviceFingerprint();
    }
}
