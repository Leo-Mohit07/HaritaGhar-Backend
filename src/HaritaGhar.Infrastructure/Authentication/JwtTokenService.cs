using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Domain.Users;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HaritaGhar.Infrastructure.Authentication;

internal sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider) : ITokenService
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken CreateAccessToken(User user, RefreshToken session)
    {
        var settings = options.Value;
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var expiresAtUtc = nowUtc.AddMinutes(settings.AccessTokenMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = nowUtc,
            NotBefore = nowUtc,
            Expires = expiresAtUtc,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString()),
                new Claim(JwtRegisteredClaimNames.Sid, session.Id.ToString()),
                .. user.Roles.Select(role => new Claim(ClaimTypes.Role, role.ToString()))
            ]),
            SigningCredentials = new SigningCredentials(CreateSigningKey(settings.Secret), SecurityAlgorithms.HmacSha256)
        };

        return new AccessToken(_handler.CreateToken(descriptor), expiresAtUtc);
    }

    // 64 random bytes, base64url encoded. Only the SHA-256 hash is stored, so the raw value exists
    // only in this response and on the client device.
    public GeneratedRefreshToken GenerateRefreshToken()
    {
        var rawToken = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
        return new GeneratedRefreshToken(rawToken, HashRefreshToken(rawToken));
    }

    // A plain SHA-256 is enough here (unlike OTPs) because the token has 512 bits of entropy and
    // cannot be brute forced.
    public string HashRefreshToken(string rawToken) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    public TimeSpan GetRefreshTokenLifetime(User user)
    {
        if (user.IsAdmin)
        {
            return TimeSpan.FromHours(8);
        }

        return user.Has(UserRole.Partner) ? TimeSpan.FromDays(7) : TimeSpan.FromDays(30);
    }

    internal static SymmetricSecurityKey CreateSigningKey(string secret) => new(Encoding.UTF8.GetBytes(secret));
}
