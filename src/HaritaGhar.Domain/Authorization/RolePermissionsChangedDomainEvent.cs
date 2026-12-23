using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Domain.Authorization;

public sealed record RolePermissionsChangedDomainEvent(UserRole Role, string PermissionCode, bool Granted) : DomainEvent;
