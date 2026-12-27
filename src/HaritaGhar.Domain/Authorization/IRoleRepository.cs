namespace HaritaGhar.Domain.Authorization;

public interface IRoleRepository
{
    Task<Role?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Role?> FindByNameAsync(string name, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Permission>> ListPermissionsAsync(CancellationToken cancellationToken = default);

    Task<bool> IsInUseAsync(Guid id, CancellationToken cancellationToken = default);

    void Add(Role role);

    void Remove(Role role);

    void Add(Permission permission);
}
