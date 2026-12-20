using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Persistence.Seeding;

// Credentials for the very first SuperAdmin. Read from secrets on startup and used only while no
// admin exists, so a fresh environment can be logged into without hand-written SQL, and so changing
// these values later can never overwrite a real admin's password.
public sealed class InitialAdminOptions
{
    public const string SectionName = "InitialAdmin";

    public string Email { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}

internal sealed class InitialAdminSeeder(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    ApplicationDbContext dbContext,
    IOptions<InitialAdminOptions> options,
    TimeProvider timeProvider,
    ILogger<InitialAdminSeeder> logger)
{
    private const int MinimumPasswordLength = 12;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;

        if (string.IsNullOrWhiteSpace(settings.Email) || string.IsNullOrWhiteSpace(settings.Password))
        {
            return;
        }

        if (await userRepository.AnyAdminExistsAsync(cancellationToken))
        {
            return;
        }

        var email = Email.Create(settings.Email);
        if (email.IsFailure || settings.Password.Length < MinimumPasswordLength)
        {
            logger.LogError("InitialAdmin settings are invalid: a valid email and a password of at least {Length} characters are required", MinimumPasswordLength);
            return;
        }

        var admin = User.CreateAdmin(email.Value, passwordHasher.Hash(settings.Password), UserRole.SuperAdmin, timeProvider.GetUtcNow().UtcDateTime);
        userRepository.Add(admin);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Created initial SuperAdmin {Email}", email.Value);
    }
}
