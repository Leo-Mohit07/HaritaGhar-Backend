using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Abstractions.Authentication;

// Who is calling, as established by the validated access token. Handlers take this instead of a user
// id from the request body, so nobody can act on another account by editing a JSON field.
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    // Throws when unauthenticated; endpoints that use it are protected by [Authorize], so reaching
    // that branch means a wiring mistake rather than a client error.
    Guid UserId { get; }

    UserRole Role { get; }

    // Null outside a request. Recorded in the audit log.
    string? IpAddress { get; }
}
