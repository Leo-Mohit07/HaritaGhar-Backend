using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Domain.Authorization;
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

internal sealed class ReactivateUserCommandValidator : AbstractValidator<ReactivateUserCommand>
{
    public ReactivateUserCommandValidator() => RuleFor(command => command.UserId).NotEmpty();
}

// One command for every kind of account. Which permission it takes depends on whose account it is, so the
// check is here and not only on the endpoint: someone who may stop an abusive customer must not be able to
// lock out a colleague.
internal sealed class UserSuspensionHandlers(
    IUserRepository userRepository,
    ICurrentUser currentUser,
    IStaffAccessProvider accessProvider,
    StaffAuthority authority,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<SuspendUserCommand>,
      ICommandHandler<ReactivateUserCommand>
{
    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public Task<Result> Handle(SuspendUserCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.UserId, user => user.Suspend(command.Reason, currentUser.UserId, Now), cancellationToken);

    public Task<Result> Handle(ReactivateUserCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.UserId, user => user.Reactivate(Now), cancellationToken);

    private async Task<Result> ChangeAsync(Guid userId, Func<User, Result> change, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        var actor = await accessProvider.GetAsync(currentUser.UserId, cancellationToken);
        if (!actor.Has(user.IsAdmin ? Permissions.StaffManage : Permissions.UsersSuspend))
        {
            return RoleErrors.BeyondOwnAuthority;
        }

        if (user.IsAdmin)
        {
            var allowed = await authority.EnsureCanManageAsync(user, cancellationToken);
            if (allowed.IsFailure)
            {
                return allowed;
            }
        }

        var result = change(user);
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await accessProvider.ForgetAsync(cancellationToken);
        return Result.Success();
    }
}
