using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Payments;

// There is no "payment received" event: OrderConfirmed already says it, and two events for one fact would
// invite two notifications. These cover the cases where the customer's money comes back.
public sealed record RefundRequestedDomainEvent(Guid RefundId, Guid OrderId, Guid CustomerId, long AmountInPaise, string Reason) : DomainEvent;

public sealed record RefundCompletedDomainEvent(Guid RefundId, Guid OrderId, Guid CustomerId, long AmountInPaise) : DomainEvent;

// Meant for the operations team, not the customer.
public sealed record RefundFailedDomainEvent(Guid RefundId, Guid OrderId, Guid CustomerId, long AmountInPaise) : DomainEvent;
