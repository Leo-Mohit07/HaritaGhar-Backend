using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Authorization;

// Answers "what may this role do". Checked on every admin request, so it is cached and invalidated
// whenever an admin grants or revokes something.
public interface IPermissionProvider
{
    Task<IReadOnlySet<string>> GetPermissionsAsync(UserRole role, CancellationToken cancellationToken = default);
}
