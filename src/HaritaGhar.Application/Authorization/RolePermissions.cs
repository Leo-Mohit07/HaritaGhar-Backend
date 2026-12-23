using FluentValidation;
using HaritaGhar.Application.Abstractions.Caching;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Caching.Hybrid;

namespace HaritaGhar.Application.Authorization;

public sealed record PermissionResponse(string Code, string Description);

public sealed record RoleResponse(string Role, IReadOnlyList<string> Permissions);

public sealed record RolesAndPermissionsResponse(IReadOnlyList<RoleResponse> Roles, IReadOnlyList<PermissionResponse> Permissions);

public sealed record ListRolesQuery : IQuery<RolesAndPermissionsResponse>;

public sealed record ChangeRolePermissionCommand(UserRole Role, string PermissionCode, bool Grant) : ICommand;

internal sealed class ChangeRolePermissionCommandValidator : AbstractValidator<ChangeRolePermissionCommand>
{
    public ChangeRolePermissionCommandValidator()
    {
        // Only admin roles carry permissions; customers and partners are governed by their own policies.
        RuleFor(command => command.Role).Must(role => role is UserRole.Admin or UserRole.SuperAdmin)
            .WithMessage("Role must be Admin or SuperAdmin.");
        RuleFor(command => command.PermissionCode).NotEmpty().MaximumLength(Permission.CodeMaxLength);
    }
}

internal sealed class RolePermissionHandlers(IRoleRepository roleRepository, IUnitOfWork unitOfWork, HybridCache cache, TimeProvider timeProvider)
    : IQueryHandler<ListRolesQuery, RolesAndPermissionsResponse>,
      ICommandHandler<ChangeRolePermissionCommand>
{
    public async Task<Result<RolesAndPermissionsResponse>> Handle(ListRolesQuery query, CancellationToken cancellationToken)
    {
        var roles = await roleRepository.ListAsync(cancellationToken);
        var permissions = await roleRepository.ListPermissionsAsync(cancellationToken);

        return new RolesAndPermissionsResponse(
            [.. roles.OrderBy(role => role.Name).Select(role => new RoleResponse(
                role.Name.ToString(),
                [.. role.Grants.Select(grant => grant.PermissionCode).Order()]))],
            [.. permissions.OrderBy(permission => permission.Code).Select(permission => new PermissionResponse(permission.Code, permission.Description))]);
    }

    public async Task<Result> Handle(ChangeRolePermissionCommand command, CancellationToken cancellationToken)
    {
        var role = await roleRepository.GetAsync(command.Role, cancellationToken);
        if (role is null)
        {
            return RoleErrors.NotFound;
        }

        if (command.Grant && !await roleRepository.PermissionExistsAsync(command.PermissionCode, cancellationToken))
        {
            return RoleErrors.PermissionNotFound;
        }

        var result = command.Grant
            ? role.Grant(command.PermissionCode, timeProvider.GetUtcNow().UtcDateTime)
            : role.Revoke(command.PermissionCode);

        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Drop cached permission sets so the change applies on the next request rather than after expiry.
        await cache.RemoveByTagAsync(CacheTags.Permissions, cancellationToken);
        return Result.Success();
    }
}
