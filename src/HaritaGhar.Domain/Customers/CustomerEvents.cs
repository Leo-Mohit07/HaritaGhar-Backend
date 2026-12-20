using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Customers;

public sealed record CustomerProfileCreatedDomainEvent(Guid CustomerId, Guid UserId) : DomainEvent;

public sealed record CustomerAddressAddedDomainEvent(Guid CustomerId, Guid AddressId) : DomainEvent;

public sealed record CustomerDefaultAddressChangedDomainEvent(Guid CustomerId, Guid AddressId) : DomainEvent;
