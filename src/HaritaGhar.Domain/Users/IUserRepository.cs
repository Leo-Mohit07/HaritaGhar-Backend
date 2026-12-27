using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Users;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<User?> GetByPhoneAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default);

    Task<User?> GetByEmailAsync(Email email, CancellationToken cancellationToken = default);

    Task<User?> GetByRefreshTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    Task<bool> AnyAdminExistsAsync(CancellationToken cancellationToken = default);

    // One atomic update rather than load, count and save, so guesses sent in parallel are all counted.
    Task RecordFailedSignInAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken = default);

    void Add(User user);
}

public interface IOtpRequestRepository
{
    Task<OtpRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    // Backs the per-number rate limit. Counting rows in PostgreSQL means the limit holds across every
    // API instance without needing Redis yet.
    Task<int> CountSinceAsync(PhoneNumber phoneNumber, DateTime sinceUtc, CancellationToken cancellationToken = default);

    void Add(OtpRequest otpRequest);
}
