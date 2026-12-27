using HaritaGhar.Domain.Commissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class CommissionRateConfiguration : IEntityTypeConfiguration<CommissionRate>
{
    public void Configure(EntityTypeBuilder<CommissionRate> builder)
    {
        builder.ToTable("commission_rates", Schemas.Commissions, table =>
            table.HasCheckConstraint("ck_commission_rates_rate", $"rate_basis_points BETWEEN 0 AND {CommissionRate.MaxRateBasisPoints}"));
        builder.HasKey(rate => rate.Id);
        builder.Property(rate => rate.Capability).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(rate => new { rate.Capability, rate.EffectiveFromUtc }).IsUnique();
    }
}
