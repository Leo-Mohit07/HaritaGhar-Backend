using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Authorization;

public sealed record RolePermissionsChangedDomainEvent(Guid RoleId, string PermissionCode, bool Granted) : DomainEvent;
