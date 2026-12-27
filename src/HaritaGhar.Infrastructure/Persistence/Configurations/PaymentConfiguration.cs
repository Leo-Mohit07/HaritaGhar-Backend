using HaritaGhar.Domain.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", Schemas.Payments);
        builder.HasKey(payment => payment.Id);

        builder.Property(payment => payment.Amount).HasConversion(ValueConverters.Rupees).HasColumnName("amount_in_paise");
        builder.Property(payment => payment.ProviderOrderId).HasMaxLength(Payment.ProviderIdMaxLength).IsRequired();
        builder.Property(payment => payment.ProviderPaymentId).HasMaxLength(Payment.ProviderIdMaxLength);
        builder.Property(payment => payment.Method).HasMaxLength(Payment.MethodMaxLength);
        builder.Property(payment => payment.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property<uint>("xmin").IsRowVersion();

        // One checkout per order, even when two requests to start paying race each other.
        builder.HasIndex(payment => payment.OrderId).IsUnique();
        builder.HasIndex(payment => payment.ProviderOrderId).IsUnique();
        builder.HasIndex(payment => payment.NextCheckAtUtc).HasFilter("next_check_at_utc IS NOT NULL");
    }
}

internal sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("refunds", Schemas.Payments);
        builder.HasKey(refund => refund.Id);

        // Unlike a payment, a refund can be in another currency: receiving one is a reason to refund.
        builder.ComplexProperty(refund => refund.Amount, amount =>
        {
            amount.Property(money => money.AmountInPaise).HasColumnName("amount_in_paise");
            amount.Property(money => money.Currency).HasColumnName("currency").HasMaxLength(3);
        });

        builder.Property(refund => refund.ProviderPaymentId).HasMaxLength(Payment.ProviderIdMaxLength).IsRequired();
        builder.Property(refund => refund.ProviderRefundId).HasMaxLength(Payment.ProviderIdMaxLength);
        builder.Property(refund => refund.Reason).HasConversion<string>().HasMaxLength(30);
        builder.Property(refund => refund.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(refund => refund.LastError).HasMaxLength(Refund.LastErrorMaxLength);
        builder.Property<uint>("xmin").IsRowVersion();

        // A refund without its payment could not be explained to anyone, so not even a manual script may
        // delete a payment that has one.
        builder.HasOne<Payment>().WithMany().HasForeignKey(refund => refund.PaymentId).OnDelete(DeleteBehavior.Restrict);

        // The backstop against refunding one payment twice when two webhooks for it arrive together.
        builder.HasIndex(refund => refund.ProviderPaymentId).IsUnique();
        builder.HasIndex(refund => refund.OrderId);
        builder.HasIndex(refund => new { refund.Status, refund.CreatedAtUtc });
        builder.HasIndex(refund => refund.NextAttemptAtUtc).HasFilter("next_attempt_at_utc IS NOT NULL");
    }
}
