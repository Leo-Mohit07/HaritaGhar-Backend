using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Abstractions.Authentication;

public sealed record AccessToken(string Token, DateTime ExpiresAtUtc);

public sealed record GeneratedRefreshToken(string RawToken, string TokenHash);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user, RefreshToken session);

    GeneratedRefreshToken GenerateRefreshToken();

    string HashRefreshToken(string rawToken);

    // Customers stay signed in for a month because re-entering an OTP to reorder plants is friction;
    // partners get a week because their account receives money, also when they buy with it;
    // admins get a working day because their sessions can change other people's data.
    TimeSpan GetRefreshTokenLifetime(User user);
}
