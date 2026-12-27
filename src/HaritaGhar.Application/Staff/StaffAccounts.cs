using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Staff;

public sealed record StaffResponse(
    Guid Id,
    string? Name,
    string? Email,
    bool IsSuperAdmin,
    Guid? RoleId,
    string? RoleName,
    string Status,
    bool IsMfaEnabled,
    bool HasTemporaryPassword,
    DateTime CreatedAtUtc,
    DateTime? LastSignInAtUtc);

// The password is shown this once. We have no mail service yet, so whoever added the person passes it on.
public sealed record TemporaryPasswordResponse(Guid StaffId, string TemporaryPassword, DateTime ExpiresAtUtc);

public interface IStaffQueries
{
    // Null when the account does not exist or is not staff.
    Task<StaffAccess?> GetAccessAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffResponse>> ListAsync(CancellationToken cancellationToken = default);
}

public sealed record ListStaffQuery : IQuery<IReadOnlyList<StaffResponse>>;

// Exactly one of RoleId and IsSuperAdmin, so leaving the role out by mistake never creates an owner.
public sealed record AddStaffCommand(string Name, string Email, Guid? RoleId, bool IsSuperAdmin) : ICommand<TemporaryPasswordResponse>;

public sealed record ChangeStaffRoleCommand(Guid StaffId, Guid? RoleId, bool IsSuperAdmin) : ICommand;

public sealed record ResetStaffPasswordCommand(Guid StaffId) : ICommand<TemporaryPasswordResponse>;

public sealed record ResetStaffMfaCommand(Guid StaffId) : ICommand;

internal sealed class AddStaffCommandValidator : AbstractValidator<AddStaffCommand>
{
    public AddStaffCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(User.StaffNameMaxLength);
        RuleFor(command => command.Email).Must(email => Email.Create(email).IsSuccess).WithMessage("Email address is not valid.");
        RuleFor(command => command.RoleId).Must((command, roleId) => roleId.HasValue != command.IsSuperAdmin)
            .WithMessage("Choose a role, or make the person a SuperAdmin, but not both.");
    }
}

internal sealed class ChangeStaffRoleCommandValidator : AbstractValidator<ChangeStaffRoleCommand>
{
    public ChangeStaffRoleCommandValidator()
    {
        RuleFor(command => command.StaffId).NotEmpty();
        RuleFor(command => command.RoleId).Must((command, roleId) => roleId.HasValue != command.IsSuperAdmin)
            .WithMessage("Choose a role, or make the person a SuperAdmin, but not both.");
    }
}

internal sealed class ResetStaffPasswordCommandValidator : AbstractValidator<ResetStaffPasswordCommand>
{
    public ResetStaffPasswordCommandValidator() => RuleFor(command => command.StaffId).NotEmpty();
}

internal sealed class ResetStaffMfaCommandValidator : AbstractValidator<ResetStaffMfaCommand>
{
    public ResetStaffMfaCommandValidator() => RuleFor(command => command.StaffId).NotEmpty();
}

// Nobody can manage their own account here, which also means the last SuperAdmin can never be removed.
internal sealed class StaffAccountHandlers(
    IUserRepository userRepository,
    IStaffQueries staffQueries,
    IPasswordHasher passwordHasher,
    StaffAuthority authority,
    IStaffAccessProvider accessProvider,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : IQueryHandler<ListStaffQuery, IReadOnlyList<StaffResponse>>,
      ICommandHandler<AddStaffCommand, TemporaryPasswordResponse>,
      ICommandHandler<ChangeStaffRoleCommand>,
      ICommandHandler<ResetStaffPasswordCommand, TemporaryPasswordResponse>,
      ICommandHandler<ResetStaffMfaCommand>
{
    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    public async Task<Result<IReadOnlyList<StaffResponse>>> Handle(ListStaffQuery query, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<StaffResponse>>.Success(await staffQueries.ListAsync(cancellationToken));

    public async Task<Result<TemporaryPasswordResponse>> Handle(AddStaffCommand command, CancellationToken cancellationToken)
    {
        var allowed = await authority.EnsureCanAssignAsync(command.RoleId, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var email = Email.Create(command.Email).Value;
        if (await userRepository.GetByEmailAsync(email, cancellationToken) is not null)
        {
            return UserErrors.EmailAlreadyRegistered;
        }

        var password = SecretCodes.TemporaryPassword();
        var staff = User.CreateStaff(command.Name, email, command.RoleId, passwordHasher.Hash(password), Now);
        userRepository.Add(staff);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new TemporaryPasswordResponse(staff.Id, password, staff.TemporaryPasswordExpiresAtUtc!.Value);
    }

    public async Task<Result> Handle(ChangeStaffRoleCommand command, CancellationToken cancellationToken)
    {
        var allowed = await authority.EnsureCanAssignAsync(command.RoleId, cancellationToken);
        return allowed.IsFailure
            ? allowed
            : await ChangeAsync(command.StaffId, staff => staff.ChangeStaffRole(command.RoleId, Now), cancellationToken);
    }

    public async Task<Result<TemporaryPasswordResponse>> Handle(ResetStaffPasswordCommand command, CancellationToken cancellationToken)
    {
        var password = SecretCodes.TemporaryPassword();
        var expiresAtUtc = Now.Add(User.TemporaryPasswordLifetime);
        var result = await ChangeAsync(command.StaffId, staff => staff.ResetPassword(passwordHasher.Hash(password), Now), cancellationToken);
        return result.IsFailure ? result.Error : new TemporaryPasswordResponse(command.StaffId, password, expiresAtUtc);
    }

    public Task<Result> Handle(ResetStaffMfaCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.StaffId, staff => staff.ResetMfa(Now), cancellationToken);

    private async Task<Result> ChangeAsync(Guid staffId, Func<User, Result> change, CancellationToken cancellationToken)
    {
        var staff = await userRepository.GetByIdAsync(staffId, cancellationToken);
        if (staff is null)
        {
            return UserErrors.NotStaff;
        }

        var allowed = await authority.EnsureCanManageAsync(staff, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        var result = change(staff);
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await accessProvider.ForgetAsync(cancellationToken);
        return Result.Success();
    }
}
