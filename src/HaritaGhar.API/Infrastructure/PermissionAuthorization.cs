using System.Security.Claims;
using HaritaGhar.Application.Authorization;
using HaritaGhar.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HaritaGhar.API.Infrastructure;

// Fine-grained admin checks, ported from ZigoNow's HasPermission attribute. Roles say who you are;
// permissions say what an admin may do, and the owner can change them at runtime without a deploy.
// The attribute carries its own requirement, so no named policy has to be registered per permission.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
internal sealed class HasPermissionAttribute(string permission) : AuthorizeAttribute, IAuthorizationRequirementData
{
    public string Permission { get; } = permission;

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [new PermissionRequirement(Permission)];
}

internal sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

// Looks the account up instead of trusting the token, so a suspended or demoted staff member is stopped on
// their next request rather than when the token runs out.
internal sealed class PermissionAuthorizationHandler(IStaffAccessProvider accessProvider) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        // Every endpoint with a permission also requires a staff role, so for others there is nothing to look up.
        if (!context.User.IsInRole(nameof(UserRole.Admin)) && !context.User.IsInRole(nameof(UserRole.SuperAdmin)))
        {
            return;
        }

        if (!Guid.TryParse(context.User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
            || !long.TryParse(context.User.FindFirstValue(JwtRegisteredClaimNames.Iat), out var issuedAt))
        {
            return;
        }

        var access = await accessProvider.GetAsync(userId);
        if (access.Accepts(DateTimeOffset.FromUnixTimeSeconds(issuedAt)) && access.Has(requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
