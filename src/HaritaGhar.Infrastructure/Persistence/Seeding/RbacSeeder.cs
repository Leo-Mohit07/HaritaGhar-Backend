using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Logging;

namespace HaritaGhar.Infrastructure.Persistence.Seeding;

// Keeps the permissions table in step with the codes the application checks. Ported from ZigoNow's
// RbacSeeder with one deliberate change: default grants are applied only when a permission or role is
// first created. ZigoNow re-granted on every start, which silently undid any revocation an admin made.
internal sealed class RbacSeeder(IRoleRepository roleRepository, ApplicationDbContext dbContext, TimeProvider timeProvider, ILogger<RbacSeeder> logger)
{
    private static readonly UserRole[] AdminRoles = [UserRole.Admin, UserRole.SuperAdmin];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var existingPermissions = (await roleRepository.ListPermissionsAsync(cancellationToken)).Select(permission => permission.Code).ToHashSet();
        List<string> newPermissions = [];

        foreach (var (code, description) in Permissions.All)
        {
            if (existingPermissions.Contains(code))
            {
                continue;
            }

            roleRepository.Add(Permission.Create(code, description, nowUtc));
            newPermissions.Add(code);
        }

        foreach (var roleName in AdminRoles)
        {
            var role = await roleRepository.GetAsync(roleName, cancellationToken);
            var isNewRole = role is null;

            if (role is null)
            {
                role = Role.Create(roleName, nowUtc);
                roleRepository.Add(role);
            }

            // A new role gets its full default set; an existing role only gets defaults for permissions
            // that did not exist until this release.
            var toGrant = Permissions.DefaultFor(roleName).Where(code => isNewRole || newPermissions.Contains(code));
            foreach (var code in toGrant)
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
