using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Taxes;

// A GST rate that products, rentals and contracts point at. Ported from ZigoNow's Catalog TaxRule,
// but the free-text formula was replaced by an explicit inclusive or exclusive calculation: a stored
// formula string cannot be checked by the compiler and was always one of two shapes anyway.
public sealed class TaxRule : AggregateRoot
{
    public const int NameMaxLength = 100;
    public const int HsnMaxLength = 10;

    // 40 percent has been the highest GST slab since September 2025, so anything above it is a typo rather than a real rate.
    public const int MaxRateBasisPoints = 4_000;

    private TaxRule(Guid id, string name, string? hsnOrSacCode, int rateBasisPoints, TaxTreatment treatment, TaxAppliesTo appliesTo, DateTime nowUtc)
        : base(id)
    {
        Name = name;
        HsnOrSacCode = hsnOrSacCode;
        RateBasisPoints = rateBasisPoints;
        Treatment = treatment;
        AppliesTo = appliesTo;
        IsActive = true;
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    private TaxRule()
    {
    }

    public string Name { get; private set; } = string.Empty;

    // HSN for goods, SAC for services. Printed on invoices and required for GST returns.
    public string? HsnOrSacCode { get; private set; }

    // Stored in basis points (1 percent = 100) so rates like 2.5 percent need no floating point.
    public int RateBasisPoints { get; private set; }

    public TaxTreatment Treatment { get; private set; }

    public TaxAppliesTo AppliesTo { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<TaxRule> Create(string name, string? hsnOrSacCode, int rateBasisPoints, TaxTreatment treatment, TaxAppliesTo appliesTo, DateTime nowUtc)
    {
        if (rateBasisPoints is < 0 or > MaxRateBasisPoints)
        {
            return TaxErrors.InvalidRate;
        }

        var rule = new TaxRule(Guid.CreateVersion7(), name.Trim(), hsnOrSacCode?.Trim(), rateBasisPoints, treatment, appliesTo, nowUtc);
        rule.RaiseDomainEvent(new TaxRuleChangedDomainEvent(rule.Id));
        return rule;
    }

    public Result Update(string name, string? hsnOrSacCode, int rateBasisPoints, TaxTreatment treatment, TaxAppliesTo appliesTo, DateTime nowUtc)
    {
        if (rateBasisPoints is < 0 or > MaxRateBasisPoints)
        {
            return TaxErrors.InvalidRate;
        }

        Name = name.Trim();
        HsnOrSacCode = hsnOrSacCode?.Trim();
        RateBasisPoints = rateBasisPoints;
        Treatment = treatment;
        AppliesTo = appliesTo;
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new TaxRuleChangedDomainEvent(Id));
        return Result.Success();
    }

    // Rules are switched off rather than deleted, because past orders and invoices still refer to them.
    public void SetActive(bool isActive, DateTime nowUtc)
    {
        IsActive = isActive;
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new TaxRuleChangedDomainEvent(Id));
    }

    // price is the amount as listed: for inclusive rules it already contains tax, for exclusive rules it
    // does not. Rounding is to the nearest paisa, half away from zero, done once on the total tax so the
    // CGST and SGST halves always add back up exactly.
    public TaxBreakdown Calculate(Money price, bool isInterState)
    {
        var amount = price.AmountInPaise;
        var rate = RateBasisPoints;

        long taxable;
        long tax;

        if (Treatment == TaxTreatment.Inclusive)
        {
            tax = (long)Math.Round(amount * (decimal)rate / (10_000m + rate), MidpointRounding.AwayFromZero);
            taxable = amount - tax;
        }
        else
        {
            taxable = amount;
            tax = (long)Math.Round(amount * (decimal)rate / 10_000m, MidpointRounding.AwayFromZero);
        }

        long cgst = 0, sgst = 0, igst = 0;
        if (isInterState)
        {
            igst = tax;
        }
        else
        {
            // When the tax is an odd number of paise the extra paisa goes to CGST, so the halves sum to the total.
            sgst = tax / 2;
            cgst = tax - sgst;
        }

        Money ToMoney(long paise) => Money.FromValidated(paise, price.Currency);

        return new TaxBreakdown(ToMoney(taxable), ToMoney(cgst), ToMoney(sgst), ToMoney(igst), ToMoney(tax), ToMoney(taxable + tax), rate);
    }
}
