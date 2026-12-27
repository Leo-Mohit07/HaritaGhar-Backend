using HaritaGhar.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

// The AddStaffSecurity migration also puts a trigger on this table that refuses updates and deletes.
internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("entries", Schemas.Audit);
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Property(entry => entry.Action).HasMaxLength(AuditEntry.ActionMaxLength).IsRequired();
        builder.Property(entry => entry.Details).HasColumnType("jsonb");
        builder.Property(entry => entry.IpAddress).HasMaxLength(AuditEntry.IpAddressMaxLength);

        // The questions people ask: what happened lately, what did this person do, what happened to this record.
        builder.HasIndex(entry => entry.OccurredAtUtc);
        builder.HasIndex(entry => new { entry.ActorId, entry.OccurredAtUtc });
        builder.HasIndex(entry => new { entry.SubjectId, entry.OccurredAtUtc });
    }
}
