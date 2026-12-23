using HaritaGhar.Domain.Users;

namespace HaritaGhar.Domain.Authorization;

public interface IRoleRepository
{
    Task<Role?> GetAsync(UserRole name, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Permission>> ListPermissionsAsync(CancellationToken cancellationToken = default);

    Task<bool> PermissionExistsAsync(string code, CancellationToken cancellationToken = default);

    void Add(Role role);

    void Add(Permission permission);
}
