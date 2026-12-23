using HaritaGhar.Domain.Taxes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class TaxRuleConfiguration : IEntityTypeConfiguration<TaxRule>
{
    public void Configure(EntityTypeBuilder<TaxRule> builder)
    {
        builder.ToTable("tax_rules", Schemas.Taxes);
        builder.HasKey(rule => rule.Id);
        builder.Property(rule => rule.Name).HasMaxLength(TaxRule.NameMaxLength).IsRequired();
        builder.Property(rule => rule.HsnOrSacCode).HasMaxLength(TaxRule.HsnMaxLength);
        builder.Property(rule => rule.Treatment).HasConversion<string>().HasMaxLength(20);
        builder.Property(rule => rule.AppliesTo).HasConversion<string>().HasMaxLength(20);
        builder.Property<uint>("xmin").IsRowVersion();
        builder.HasIndex(rule => rule.Name).IsUnique();

        // A database-level guard matching the domain rule, in case a script ever writes here directly.
        builder.ToTable(table => table.HasCheckConstraint("ck_tax_rules_rate", $"rate_basis_points BETWEEN 0 AND {TaxRule.MaxRateBasisPoints}"));
    }
}
