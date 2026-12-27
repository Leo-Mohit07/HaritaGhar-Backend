namespace HaritaGhar.Application.Abstractions.Authentication;

// Who is calling, as established by the validated access token. Handlers take this instead of a user
// id from the request body, so nobody can act on another account by editing a JSON field.
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    // Throws when unauthenticated; endpoints that use it are protected by [Authorize], so reaching
    // that branch means a wiring mistake rather than a client error.
    Guid UserId { get; }

    // Whether this is an Admin or SuperAdmin. What they may do is decided by IStaffAccessProvider.
    bool IsStaff { get; }

    // The refresh token that came with this access token, which tells us the device. Null for older tokens.
    Guid? SessionId { get; }

    // Null outside a request. Recorded in the audit log.
    string? IpAddress { get; }
}
