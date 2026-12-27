using System.Security.Claims;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Domain.Users;
using Microsoft.IdentityModel.JsonWebTokens;

namespace HaritaGhar.API.Infrastructure;

// Reads identity from the already validated JWT on the current request.
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public Guid UserId =>
        Guid.TryParse(Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("The current request has no authenticated user.");

    public bool IsStaff => Principal is { } user && (user.IsInRole(nameof(UserRole.Admin)) || user.IsInRole(nameof(UserRole.SuperAdmin)));

    public Guid? SessionId => Guid.TryParse(Principal?.FindFirstValue(JwtRegisteredClaimNames.Sid), out var id) ? id : null;

    public string? IpAddress => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
