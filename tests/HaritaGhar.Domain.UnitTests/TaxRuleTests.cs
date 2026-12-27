using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Taxes;

namespace HaritaGhar.Domain.UnitTests;

public sealed class TaxRuleTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);

    private static TaxRule Rule(int basisPoints, TaxTreatment treatment) =>
        TaxRule.Create("GST", "0602", basisPoints, treatment, TaxAppliesTo.Goods, Now).Value;

    [Fact]
    public void Exclusive_rate_is_added_on_top_and_split_between_cgst_and_sgst()
    {
        var breakdown = Rule(1800, TaxTreatment.Exclusive).Calculate(Money.Create(10_000).Value, isInterState: false);

        breakdown.TaxableValue.AmountInPaise.ShouldBe(10_000);
        breakdown.Cgst.AmountInPaise.ShouldBe(900);
        breakdown.Sgst.AmountInPaise.ShouldBe(900);
        breakdown.Igst.AmountInPaise.ShouldBe(0);
        breakdown.Total.AmountInPaise.ShouldBe(11_800);
    }

    [Fact]
    public void Inclusive_rate_is_carved_out_of_the_price()
    {
        var breakdown = Rule(1800, TaxTreatment.Inclusive).Calculate(Money.Create(11_800).Value, isInterState: false);

        breakdown.TaxableValue.AmountInPaise.ShouldBe(10_000);
        breakdown.TotalTax.AmountInPaise.ShouldBe(1_800);
        breakdown.Total.AmountInPaise.ShouldBe(11_800);
    }

    [Fact]
    public void Inter_state_sale_puts_all_tax_in_igst()
    {
        var breakdown = Rule(500, TaxTreatment.Exclusive).Calculate(Money.Create(10_000).Value, isInterState: true);

        breakdown.Igst.AmountInPaise.ShouldBe(500);
        breakdown.Cgst.AmountInPaise.ShouldBe(0);
        breakdown.Sgst.AmountInPaise.ShouldBe(0);
    }

    [Fact]
    public void Odd_paise_never_go_missing_in_the_split()
    {
        // 5 percent of 1,010 paise is 50.5, rounded to 51; the halves must still add back to 51.
        var breakdown = Rule(500, TaxTreatment.Exclusive).Calculate(Money.Create(1_010).Value, isInterState: false);

        (breakdown.Cgst.AmountInPaise + breakdown.Sgst.AmountInPaise).ShouldBe(breakdown.TotalTax.AmountInPaise);
    }

    [Fact]
    public void Rate_above_the_highest_gst_slab_is_rejected() =>
        TaxRule.Create("Bad", null, 4_100, TaxTreatment.Exclusive, TaxAppliesTo.Goods, Now).IsFailure.ShouldBeTrue();
}
