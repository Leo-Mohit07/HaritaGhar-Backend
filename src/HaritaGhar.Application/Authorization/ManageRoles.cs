using FluentValidation;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Common;

namespace HaritaGhar.Application.Authorization;

public sealed record PermissionResponse(string Code, string Description);

public sealed record RoleResponse(Guid Id, string Name, string Description, bool IsBuiltIn, IReadOnlyList<string> Permissions)
{
    public static RoleResponse From(Role role) =>
        new(role.Id, role.Name, role.Description, role.IsBuiltIn, [.. role.Grants.Select(grant => grant.PermissionCode).Order()]);
}

public sealed record RolesAndPermissionsResponse(IReadOnlyList<RoleResponse> Roles, IReadOnlyList<PermissionResponse> Permissions);

public sealed record ListRolesQuery : IQuery<RolesAndPermissionsResponse>;

public sealed record CreateRoleCommand(string Name, string? Description, IReadOnlyList<string> Permissions) : ICommand<RoleResponse>;

public sealed record UpdateRoleCommand(Guid RoleId, string Name, string? Description) : ICommand;

public sealed record DeleteRoleCommand(Guid RoleId) : ICommand;

public sealed record ChangeRolePermissionCommand(Guid RoleId, string PermissionCode, bool Grant) : ICommand;

internal sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Role.NameMaxLength);
        RuleFor(command => command.Description).MaximumLength(Role.DescriptionMaxLength);
        RuleForEach(command => command.Permissions).NotEmpty().MaximumLength(Permission.CodeMaxLength);
    }
}

internal sealed class UpdateRoleCommandValidator : AbstractValidator<UpdateRoleCommand>
{
    public UpdateRoleCommandValidator()
    {
        RuleFor(command => command.RoleId).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(Role.NameMaxLength);
        RuleFor(command => command.Description).MaximumLength(Role.DescriptionMaxLength);
    }
}

internal sealed class DeleteRoleCommandValidator : AbstractValidator<DeleteRoleCommand>
{
    public DeleteRoleCommandValidator() => RuleFor(command => command.RoleId).NotEmpty();
}

internal sealed class ChangeRolePermissionCommandValidator : AbstractValidator<ChangeRolePermissionCommand>
{
    public ChangeRolePermissionCommandValidator()
    {
        RuleFor(command => command.RoleId).NotEmpty();
        RuleFor(command => command.PermissionCode).NotEmpty().MaximumLength(Permission.CodeMaxLength);
    }
}

internal sealed class RoleHandlers(
    IRoleRepository roleRepository,
    StaffAuthority authority,
    IStaffAccessProvider accessProvider,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : IQueryHandler<ListRolesQuery, RolesAndPermissionsResponse>,
      ICommandHandler<CreateRoleCommand, RoleResponse>,
      ICommandHandler<UpdateRoleCommand>,
      ICommandHandler<DeleteRoleCommand>,
      ICommandHandler<ChangeRolePermissionCommand>
{
    public async Task<Result<RolesAndPermissionsResponse>> Handle(ListRolesQuery query, CancellationToken cancellationToken)
    {
        var roles = await roleRepository.ListAsync(cancellationToken);
        var permissions = await roleRepository.ListPermissionsAsync(cancellationToken);

        return new RolesAndPermissionsResponse(
            [.. roles.OrderBy(role => role.Name).Select(RoleResponse.From)],
            [.. permissions.OrderBy(permission => permission.Code).Select(permission => new PermissionResponse(permission.Code, permission.Description))]);
    }

    public async Task<Result<RoleResponse>> Handle(CreateRoleCommand command, CancellationToken cancellationToken)
    {
        if (await roleRepository.FindByNameAsync(command.Name.Trim(), cancellationToken) is not null)
        {
            return RoleErrors.NameTaken;
        }

        string[] codes = [.. command.Permissions.Distinct()];
        if (codes.Any(code => !Exists(code)))
        {
            return RoleErrors.PermissionNotFound;
        }

        var allowed = await authority.EnsureHoldsAsync(codes, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var role = Role.Create(command.Name, command.Description ?? string.Empty, nowUtc);
        foreach (var code in codes)
        {
            role.Grant(code, nowUtc);
        }

        roleRepository.Add(role);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return RoleResponse.From(role);
    }

    public Task<Result> Handle(UpdateRoleCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.RoleId, async role =>
        {
            var sameName = await roleRepository.FindByNameAsync(command.Name.Trim(), cancellationToken);
            return sameName is not null && sameName.Id != role.Id
                ? RoleErrors.NameTaken
                : role.Describe(command.Name, command.Description ?? string.Empty);
        }, permissionCode: null, cancellationToken);

    public Task<Result> Handle(DeleteRoleCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.RoleId, async role =>
        {
            var deletable = role.EnsureCanBeDeleted();
            if (deletable.IsFailure)
            {
                return deletable;
            }

            if (await roleRepository.IsInUseAsync(role.Id, cancellationToken))
            {
                return RoleErrors.InUse;
            }

            roleRepository.Remove(role);
            return Result.Success();
        }, permissionCode: null, cancellationToken);

    public Task<Result> Handle(ChangeRolePermissionCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.RoleId, role => Task.FromResult(command switch
        {
            { Grant: true } when !Exists(command.PermissionCode) => RoleErrors.PermissionNotFound,
            { Grant: true } => role.Grant(command.PermissionCode, timeProvider.GetUtcNow().UtcDateTime),
            _ => role.Revoke(command.PermissionCode)
        }), command.PermissionCode, cancellationToken);

    private static bool Exists(string code) => Permissions.All.Any(permission => permission.Code == code);

    private async Task<Result> ChangeAsync(Guid roleId, Func<Role, Task<Result>> change, string? permissionCode, CancellationToken cancellationToken)
    {
        var role = await roleRepository.GetAsync(roleId, cancellationToken);
        if (role is null)
        {
            return RoleErrors.NotFound;
        }

        // Editing a role as a whole needs everything in it; changing one permission needs that permission.
        IEnumerable<string> needed = permissionCode is null ? role.Grants.Select(grant => grant.PermissionCode) : [permissionCode];
        var allowed = await authority.EnsureCanChangeRoleAsync(role, needed, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        var result = await change(role);
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await accessProvider.ForgetAsync(cancellationToken);
        return Result.Success();
    }
}
