using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Users;

public sealed record UserRegisteredDomainEvent(Guid UserId, UserRole Role) : DomainEvent;

// An existing account started buying or selling as well.
public sealed record UserRoleAddedDomainEvent(Guid UserId, UserRole Role) : DomainEvent;

public sealed record UserSuspendedDomainEvent(Guid UserId, string Reason, Guid SuspendedBy) : DomainEvent;

public sealed record AllSessionsRevokedDomainEvent(Guid UserId, string Reason) : DomainEvent;

public sealed record SuspiciousTokenReuseDetectedDomainEvent(Guid UserId, string IpAddress, string DeviceFingerprint) : DomainEvent;

// Deliberately carries no code. Domain events are written to the outbox table, and a raw OTP sitting
// in a jsonb column would defeat the whole point of hashing it on OtpRequest.
public sealed record OtpRequestedDomainEvent(Guid OtpRequestId, OtpPurpose Purpose, OtpChannel Channel) : DomainEvent;
