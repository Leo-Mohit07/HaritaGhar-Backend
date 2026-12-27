using HaritaGhar.Domain.Authorization;
using Microsoft.Extensions.Logging;

namespace HaritaGhar.Infrastructure.Persistence.Seeding;

// Keeps the permissions table in step with the codes the application checks. Ported from ZigoNow's
// RbacSeeder with one deliberate change: default grants are applied only when a permission or role is
// first created. ZigoNow re-granted on every start, which silently undid any revocation an admin made.
internal sealed class RbacSeeder(IRoleRepository roleRepository, ApplicationDbContext dbContext, TimeProvider timeProvider, ILogger<RbacSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var existingPermissions = (await roleRepository.ListPermissionsAsync(cancellationToken)).ToDictionary(permission => permission.Code);
        HashSet<string> newPermissions = [];

        foreach (var (code, description) in Permissions.All)
        {
            if (existingPermissions.TryGetValue(code, out var existing))
            {
                // The wording belongs to the code and may be clarified in any release.
                existing.Describe(description);
                continue;
            }

            roleRepository.Add(Permission.Create(code, description, nowUtc));
            newPermissions.Add(code);
        }

        foreach (var (name, description, defaults) in Permissions.BuiltInRoles)
        {
            var role = await roleRepository.FindByNameAsync(name, cancellationToken);
            var isNewRole = role is null;

            if (role is null)
            {
                role = Role.Create(name, description, nowUtc, isBuiltIn: true);
                roleRepository.Add(role);
            }

            // A new role gets its full default set; an existing role only gets defaults for permissions
            // that did not exist until this release. A role the owner made with the same name is theirs.
            foreach (var code in defaults.Where(code => isNewRole || (role.IsBuiltIn && newPermissions.Contains(code) && !role.Has(code))))
            {
                role.Grant(code, nowUtc);
            }
        }

        if (dbContext.ChangeTracker.HasChanges())
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Permissions seeded; {Count} new permission(s) added", newPermissions.Count);
        }
    }
}
