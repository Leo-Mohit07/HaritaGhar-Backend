using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Caching;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Caching.Hybrid;

namespace HaritaGhar.Application.Authorization;

// What a staff account may do right now. Read from the database rather than from the access token, so a
// suspension or role change counts straight away instead of when the token runs out.
public sealed record StaffAccess(bool IsActive, bool IsSuperAdmin, Guid? RoleId, IReadOnlyList<string> Permissions, DateTime? SessionsRevokedAtUtc)
{
    public static readonly StaffAccess None = new(false, false, null, [], null);

    public bool Has(string permission) => IsActive && Permissions.Contains(permission);

    // Tokens carry whole seconds, so the comparison drops the fraction as well.
    public bool Accepts(DateTimeOffset tokenIssuedAt) =>
        IsActive && (SessionsRevokedAtUtc is not { } revokedAt || tokenIssuedAt.ToUnixTimeSeconds() >= new DateTimeOffset(revokedAt).ToUnixTimeSeconds());
}

public interface IStaffAccessProvider
{
    Task<StaffAccess> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    // Called after anything that changes what staff may do.
    Task ForgetAsync(CancellationToken cancellationToken = default);
}

internal sealed class StaffAccessProvider(Staff.IStaffQueries staffQueries, HybridCache cache) : IStaffAccessProvider
{
    private static readonly HybridCacheEntryOptions EntryOptions = new()
    {
        // Checked on every staff request. With several API instances and no Redis, the others notice a
        // change when their own copy expires, so this is the longest a removed right can linger.
        Expiration = TimeSpan.FromMinutes(1),
        LocalCacheExpiration = TimeSpan.FromMinutes(1)
    };

    public async Task<StaffAccess> GetAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await cache.GetOrCreateAsync(
            $"staff-access:{userId}",
            async token => await staffQueries.GetAccessAsync(userId, token) ?? StaffAccess.None,
            EntryOptions,
            [CacheTags.StaffAccess],
            cancellationToken);

    public async Task ForgetAsync(CancellationToken cancellationToken = default) =>
        await cache.RemoveByTagAsync(CacheTags.StaffAccess, cancellationToken);
}

// Stops people from working their way up. Someone allowed to manage staff or roles could otherwise give
// themselves, or a second account, every permission they are missing.
internal sealed class StaffAuthority(IStaffAccessProvider accessProvider, IRoleRepository roleRepository, ICurrentUser currentUser)
{
    public async Task<Result> EnsureHoldsAsync(IEnumerable<string> permissions, CancellationToken cancellationToken)
    {
        var actor = await accessProvider.GetAsync(currentUser.UserId, cancellationToken);
        return actor.IsActive && (actor.IsSuperAdmin || permissions.All(actor.Has)) ? Result.Success() : RoleErrors.BeyondOwnAuthority;
    }

    public async Task<Result> EnsureCanChangeRoleAsync(Role role, IEnumerable<string> permissions, CancellationToken cancellationToken)
    {
        var actor = await accessProvider.GetAsync(currentUser.UserId, cancellationToken);
        if (!actor.IsSuperAdmin && actor.RoleId == role.Id)
        {
            return RoleErrors.CannotChangeOwnRole;
        }

        return await EnsureHoldsAsync(permissions, cancellationToken);
    }

    // No role stands for SuperAdmin, which only another SuperAdmin may hand out or touch.
    public async Task<Result> EnsureCanAssignAsync(Guid? roleId, CancellationToken cancellationToken)
    {
        if (roleId is not { } id)
        {
            var actor = await accessProvider.GetAsync(currentUser.UserId, cancellationToken);
            return actor is { IsActive: true, IsSuperAdmin: true } ? Result.Success() : RoleErrors.BeyondOwnAuthority;
        }

        var role = await roleRepository.GetAsync(id, cancellationToken);
        return role is null
            ? RoleErrors.NotFound
            : await EnsureHoldsAsync(role.Grants.Select(grant => grant.PermissionCode), cancellationToken);
    }

    // Resetting a stronger colleague's password would be a way to become them.
    public async Task<Result> EnsureCanManageAsync(User staff, CancellationToken cancellationToken)
    {
        if (!staff.IsAdmin)
        {
            return UserErrors.NotStaff;
        }

        if (staff.Id == currentUser.UserId)
        {
            return UserErrors.CannotManageSelf;
        }

        return staff.Role == UserRole.Admin && staff.StaffRoleId is null
            ? Result.Success()
            : await EnsureCanAssignAsync(staff.StaffRoleId, cancellationToken);
    }
}
