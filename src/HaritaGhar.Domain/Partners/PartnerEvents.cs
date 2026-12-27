using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Partners;

public sealed record PartnerRegisteredDomainEvent(Guid PartnerId, Guid UserId, PartnerCapabilities Capabilities) : DomainEvent;

public sealed record PartnerDocumentSubmittedDomainEvent(Guid PartnerId, Guid DocumentId, DocumentType DocumentType) : DomainEvent;

public sealed record PartnerDocumentReviewedDomainEvent(Guid PartnerId, Guid DocumentId, DocumentStatus Status, string? RejectionReason) : DomainEvent;

public sealed record PartnerActivatedDomainEvent(Guid PartnerId, Guid ActivatedBy) : DomainEvent;

public sealed record PartnerSuspendedDomainEvent(Guid PartnerId, string Reason) : DomainEvent;

public sealed record PartnerAvailabilityChangedDomainEvent(Guid PartnerId, bool IsAcceptingWork) : DomainEvent;

public sealed record PartnerSentBackToReviewDomainEvent(Guid PartnerId, string Reason) : DomainEvent;
