using System.Security.Claims;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Domain.Users;
using Microsoft.AspNetCore.Authorization;

namespace HaritaGhar.API.Infrastructure;

// Fine-grained admin checks, ported from ZigoNow's HasPermission attribute. Roles say who you are;
// permissions say what an admin may do, and a SuperAdmin can change them at runtime without a deploy.
// The attribute carries its own requirement, so no named policy has to be registered per permission.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
internal sealed class HasPermissionAttribute(string permission) : AuthorizeAttribute, IAuthorizationRequirementData
{
    public string Permission { get; } = permission;

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [new PermissionRequirement(Permission)];
}

internal sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

// Looks the permission up for the role in the token rather than putting permissions in the token itself,
// so a revocation takes effect within the cache window instead of waiting for every token to expire.
internal sealed class PermissionAuthorizationHandler(IPermissionProvider permissionProvider) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var roleClaim = context.User.FindFirstValue(ClaimTypes.Role);
        if (!Enum.TryParse<UserRole>(roleClaim, out var role))
        {
            return;
        }

        var permissions = await permissionProvider.GetPermissionsAsync(role);
        if (permissions.Contains(requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
