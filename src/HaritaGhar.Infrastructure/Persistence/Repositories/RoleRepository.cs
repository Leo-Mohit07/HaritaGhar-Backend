using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class RoleRepository(ApplicationDbContext dbContext) : IRoleRepository
{
    public Task<Role?> GetAsync(UserRole name, CancellationToken cancellationToken = default) =>
        dbContext.Set<Role>().FirstOrDefaultAsync(role => role.Name == name, cancellationToken);

    public async Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Set<Role>().AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Permission>> ListPermissionsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Set<Permission>().AsNoTracking().ToListAsync(cancellationToken);

    public Task<bool> PermissionExistsAsync(string code, CancellationToken cancellationToken = default) =>
        dbContext.Set<Permission>().AnyAsync(permission => permission.Code == code, cancellationToken);

    public void Add(Role role) => dbContext.Set<Role>().Add(role);

    public void Add(Permission permission) => dbContext.Set<Permission>().Add(permission);
}
