using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(ApplicationDbContext dbContext) : IUserRepository
{
    // Sessions and devices are always loaded with the user because almost every auth operation
    // (sign in, refresh, logout, suspend) changes them; a user has only a handful of each.
    private IQueryable<User> UsersWithSessions =>
        dbContext.Set<User>().Include(user => user.RefreshTokens).Include(user => user.Devices).AsSplitQuery();

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        UsersWithSessions.FirstOrDefaultAsync(user => user.Id == id, cancellationToken);

    public Task<User?> GetByPhoneAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default) =>
        UsersWithSessions.FirstOrDefaultAsync(user => user.PhoneNumber == phoneNumber, cancellationToken);

    public Task<User?> GetByEmailAsync(Email email, CancellationToken cancellationToken = default) =>
        UsersWithSessions.FirstOrDefaultAsync(user => user.Email == email, cancellationToken);

    public Task<User?> GetByRefreshTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        UsersWithSessions.FirstOrDefaultAsync(user => user.RefreshTokens.Any(token => token.TokenHash == tokenHash), cancellationToken);

    public Task<bool> AnyAdminExistsAsync(CancellationToken cancellationToken = default) =>
        dbContext.Set<User>().AnyAsync(user => user.Roles.Contains(UserRole.Admin) || user.Roles.Contains(UserRole.SuperAdmin), cancellationToken);

    public Task RecordFailedSignInAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var lockedUntilUtc = nowUtc.Add(User.LockoutDuration);

        // A lock that has run out starts a fresh count, otherwise the next typo would lock the account again.
        return dbContext.Set<User>().Where(user => user.Id == userId).ExecuteUpdateAsync(update => update
            .SetProperty(user => user.LockedUntilUtc, user =>
                (user.LockedUntilUtc != null ? 1 : user.FailedSignInCount + 1) >= User.MaxFailedSignIns ? lockedUntilUtc : null)
            .SetProperty(user => user.FailedSignInCount, user => user.LockedUntilUtc != null ? 1 : user.FailedSignInCount + 1),
            cancellationToken);
    }

    public void Add(User user) => dbContext.Set<User>().Add(user);
}

internal sealed class OtpRequestRepository(ApplicationDbContext dbContext) : IOtpRequestRepository
{
    public Task<OtpRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<OtpRequest>().FirstOrDefaultAsync(otp => otp.Id == id, cancellationToken);

    public Task<int> CountSinceAsync(PhoneNumber phoneNumber, DateTime sinceUtc, CancellationToken cancellationToken = default) =>
        dbContext.Set<OtpRequest>().CountAsync(otp => otp.PhoneNumber == phoneNumber && otp.CreatedAtUtc >= sinceUtc, cancellationToken);

    public void Add(OtpRequest otpRequest) => dbContext.Set<OtpRequest>().Add(otpRequest);
}
