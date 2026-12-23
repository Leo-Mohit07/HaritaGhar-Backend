using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.Suspension;

public sealed record SuspendUserCommand(Guid UserId, string Reason) : ICommand;

public sealed record ReactivateUserCommand(Guid UserId) : ICommand;

internal sealed class SuspendUserCommandValidator : AbstractValidator<SuspendUserCommand>
{
    public SuspendUserCommandValidator()
    {
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class SuspendUserCommandHandler(
    IUserRepository userRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<SuspendUserCommand>
{
    private static readonly Error CannotSuspendSelf = Error.Conflict("Auth.CannotSuspendSelf", "You cannot suspend your own account.");

    private static readonly Error CannotSuspendSuperAdmin =
        Error.Forbidden("Auth.CannotSuspendSuperAdmin", "Only a SuperAdmin can suspend another SuperAdmin.");

    public async Task<Result> Handle(SuspendUserCommand command, CancellationToken cancellationToken)
    {
        if (command.UserId == currentUser.UserId)
        {
            return CannotSuspendSelf;
        }

        var user = await userRepository.GetByIdAsync(command.UserId, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        // Without this an ordinary admin could lock the owner out of the platform.
        if (user.Role == UserRole.SuperAdmin && currentUser.Role != UserRole.SuperAdmin)
        {
            return CannotSuspendSuperAdmin;
        }

        var result = user.Suspend(command.Reason, currentUser.UserId, timeProvider.GetUtcNow().UtcDateTime);
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal sealed class ReactivateUserCommandHandler(IUserRepository userRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    : ICommandHandler<ReactivateUserCommand>
{
    public async Task<Result> Handle(ReactivateUserCommand command, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(command.UserId, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        var result = user.Reactivate(timeProvider.GetUtcNow().UtcDateTime);
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
