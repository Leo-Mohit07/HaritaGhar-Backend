using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.Logout;

// Ends the session on this device only. AllDevices is the "sign out everywhere" button for a lost phone.
public sealed record LogoutCommand(string? RefreshToken, bool AllDevices) : ICommand;

internal sealed class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    public LogoutCommandValidator()
    {
        RuleFor(command => command.RefreshToken).NotEmpty().When(command => !command.AllDevices)
            .WithMessage("Refresh token is required unless signing out of all devices.");
    }
}

internal sealed class LogoutCommandHandler(
    IUserRepository userRepository,
    ICurrentUser currentUser,
    ITokenService tokenService,
    IStaffAccessProvider accessProvider,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<LogoutCommand>
{
    public async Task<Result> Handle(LogoutCommand command, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(currentUser.UserId, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        if (command.AllDevices)
        {
            user.RevokeAllSessions("User signed out of all devices.", nowUtc);
        }
        else
        {
            user.RevokeSession(tokenService.HashRefreshToken(command.RefreshToken!), nowUtc);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (command.AllDevices && user.IsAdmin)
        {
            await accessProvider.ForgetAsync(cancellationToken);
        }

        return Result.Success();
    }
}
