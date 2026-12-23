using HaritaGhar.Application.Abstractions.Caching;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Caching.Hybrid;

namespace HaritaGhar.Application.Authorization;

internal sealed class PermissionProvider(IRoleRepository roleRepository, HybridCache cache) : IPermissionProvider
{
    private static readonly HybridCacheEntryOptions EntryOptions = new()
    {
        // Short enough that a revoked permission stops working within minutes even if an invalidation
        // message is lost between instances, long enough to keep this off the database on every call.
        Expiration = TimeSpan.FromMinutes(5),
        LocalCacheExpiration = TimeSpan.FromMinutes(1)
    };

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(UserRole role, CancellationToken cancellationToken = default)
    {
        // Customers and partners never hold admin permissions, so we skip the lookup entirely for them.
        if (role is not (UserRole.Admin or UserRole.SuperAdmin))
        {
            return new HashSet<string>();
        }

        var codes = await cache.GetOrCreateAsync(
            $"permissions:{role}",
            async token =>
            {
                var stored = await roleRepository.GetAsync(role, token);
                return stored?.Grants.Select(grant => grant.PermissionCode).ToArray() ?? [];
            },
            EntryOptions,
            [CacheTags.Permissions],
            cancellationToken);

        return codes.ToHashSet(StringComparer.Ordinal);
    }
}
