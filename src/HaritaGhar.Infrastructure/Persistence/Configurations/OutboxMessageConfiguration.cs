using HaritaGhar.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");

        builder.HasKey(message => message.Id);

        // The id comes from the domain event itself, which keeps the outbox idempotent: saving the same
        // event twice fails on the primary key instead of producing a duplicate notification.
        builder.Property(message => message.Id).ValueGeneratedNever();

        builder.Property(message => message.Type).HasMaxLength(500).IsRequired();

        builder.Property(message => message.Content).HasColumnType("jsonb").IsRequired();

        builder.Property(message => message.Error).HasMaxLength(OutboxMessage.MaxErrorLength);

        // The publisher only ever polls for pending rows in arrival order. A partial index keeps that
        // query cheap even after millions of processed rows have piled up in the table.
        builder.HasIndex(message => message.OccurredOnUtc)
            .HasFilter("processed_on_utc IS NULL")
            .HasDatabaseName("ix_outbox_messages_unprocessed");
    }
}
