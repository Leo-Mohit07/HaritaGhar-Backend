using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class RoleRepository(ApplicationDbContext dbContext) : IRoleRepository
{
    public Task<Role?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<Role>().FirstOrDefaultAsync(role => role.Id == id, cancellationToken);

    // Case-insensitive so "Finance" and "finance" cannot exist side by side and get mixed up.
    public Task<Role?> FindByNameAsync(string name, CancellationToken cancellationToken = default) =>
        dbContext.Set<Role>().FirstOrDefaultAsync(role => role.Name.ToLower() == name.ToLower(), cancellationToken);

    public async Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Set<Role>().AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Permission>> ListPermissionsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Set<Permission>().ToListAsync(cancellationToken);

    public Task<bool> IsInUseAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<User>().AnyAsync(user => user.StaffRoleId == id, cancellationToken);

    public void Add(Role role) => dbContext.Set<Role>().Add(role);

    public void Remove(Role role) => dbContext.Set<Role>().Remove(role);

    public void Add(Permission permission) => dbContext.Set<Permission>().Add(permission);
}
