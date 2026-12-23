namespace HaritaGhar.Contracts.Taxes;

// RatePercent is the GST slab as people say it (5, 12, 18, 2.5). Treatment is "Inclusive" or "Exclusive";
// AppliesTo is "Goods", "Service", "Rental" or "Contract".
public sealed record SaveTaxRuleRequest(string Name, string? HsnOrSacCode, decimal RatePercent, string Treatment, string AppliesTo);

public sealed record SetTaxRuleActiveRequest(bool IsActive);
