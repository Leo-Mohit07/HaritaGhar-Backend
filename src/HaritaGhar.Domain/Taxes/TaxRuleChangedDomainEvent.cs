using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Taxes;

public sealed record TaxRuleChangedDomainEvent(Guid TaxRuleId) : DomainEvent;
