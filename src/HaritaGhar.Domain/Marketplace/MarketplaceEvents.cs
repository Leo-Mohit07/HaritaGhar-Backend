using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Marketplace;

public sealed record PlantListingPublishedDomainEvent(Guid PlantId, Guid PartnerId) : DomainEvent;

public sealed record OrderPlacedDomainEvent(Guid OrderId, Guid CustomerId, Guid PartnerId, long TotalInPaise) : DomainEvent;

// The seller should only be told to prepare an order on this event, never on OrderPlaced.
public sealed record OrderConfirmedDomainEvent(Guid OrderId, Guid CustomerId, Guid PartnerId, long TotalInPaise) : DomainEvent;

public sealed record OrderCancelledDomainEvent(Guid OrderId, Guid CustomerId, Guid PartnerId) : DomainEvent;

public sealed record OrderExpiredDomainEvent(Guid OrderId, Guid CustomerId, Guid PartnerId) : DomainEvent;
