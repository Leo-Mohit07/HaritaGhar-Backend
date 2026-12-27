namespace HaritaGhar.Application.Users.Common;

public sealed record AuthTokenResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    Guid UserId,
    IReadOnlyList<string> Roles,
    bool IsNewUser);
