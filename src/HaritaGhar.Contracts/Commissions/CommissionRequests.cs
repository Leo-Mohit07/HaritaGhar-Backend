namespace HaritaGhar.Contracts.Commissions;

// PartnerType is a capability name such as "PlantSeller". Leave EffectiveFrom empty to start right away.
public sealed record AddCommissionRateRequest(string PartnerType, decimal RatePercent, DateTimeOffset? EffectiveFrom);
