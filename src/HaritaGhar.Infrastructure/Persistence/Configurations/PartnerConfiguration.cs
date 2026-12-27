using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Partners;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class PartnerConfiguration : IEntityTypeConfiguration<Partner>
{
    public void Configure(EntityTypeBuilder<Partner> builder)
    {
        builder.ToTable("partners", Schemas.Partners);
        builder.HasKey(partner => partner.Id);

        builder.Property(partner => partner.PhoneNumber).HasConversion(ValueConverters.PhoneNumber).HasMaxLength(PhoneNumber.MaxLength).IsRequired();
        builder.Property(partner => partner.Email).HasConversion(ValueConverters.Email!).HasMaxLength(Email.MaxLength);
        builder.Property(partner => partner.FullName).HasMaxLength(Partner.NameMaxLength).IsRequired();
        builder.Property(partner => partner.BusinessName).HasMaxLength(Partner.BusinessNameMaxLength);
        builder.Property(partner => partner.Description).HasMaxLength(Partner.DescriptionMaxLength);
        builder.Property(partner => partner.ProfilePhotoUrl).HasMaxLength(Partner.UrlMaxLength);

        // Stored as the integer bit mask so "find all gardeners" is a cheap bitwise filter in SQL.
        builder.Property(partner => partner.Capabilities).HasConversion<int>();
        builder.Property(partner => partner.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(partner => partner.ReviewReason).HasMaxLength(200);
        builder.Property(partner => partner.ServiceRadiusKm).HasPrecision(6, 2);
        builder.ComplexProperty(partner => partner.BaseLocation, location => location.MapCoordinate("base"));
        builder.Property<uint>("xmin").IsRowVersion();

        // The weekly timetable is always read and replaced as a whole, so a jsonb column is simpler and
        // faster than a child table.
        builder.Ignore(partner => partner.WorkingHours);
        builder.ComplexCollection<List<WorkingHours>, WorkingHours>("_workingHours", "WorkingHours", hours =>
        {
            hours.ToJson("working_hours");
            hours.Property(block => block.Day).HasConversion<string>();
        });

        builder.HasIndex(partner => partner.UserId).IsUnique();
        builder.HasIndex(partner => partner.Status);

        builder.HasMany(partner => partner.Documents).WithOne().HasForeignKey(document => document.PartnerId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(partner => partner.Documents).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PartnerDocumentConfiguration : IEntityTypeConfiguration<PartnerDocument>
{
    public void Configure(EntityTypeBuilder<PartnerDocument> builder)
    {
        builder.ToTable("partner_documents", Schemas.Partners);
        builder.HasKey(document => document.Id);
        builder.Property(document => document.Id).ValueGeneratedNever();

        builder.Property(document => document.DocumentType).HasConversion<string>().HasMaxLength(30);
        builder.Property(document => document.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(document => document.ContentType).HasMaxLength(PartnerDocument.ContentTypeMaxLength).IsRequired();
        builder.Property(document => document.RejectionReason).HasMaxLength(PartnerDocument.RejectionReasonMaxLength);
    }
}

internal sealed class StoredKycFileConfiguration : IEntityTypeConfiguration<StoredKycFile>
{
    public void Configure(EntityTypeBuilder<StoredKycFile> builder)
    {
        builder.ToTable("partner_document_files", Schemas.Partners);
        builder.HasKey(file => file.DocumentId);
        builder.Property(file => file.DocumentId).ValueGeneratedNever();
        builder.HasOne<PartnerDocument>().WithOne().HasForeignKey<StoredKycFile>(file => file.DocumentId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class KycRequirementConfiguration : IEntityTypeConfiguration<KycRequirement>
{
    public void Configure(EntityTypeBuilder<KycRequirement> builder)
    {
        builder.ToTable("kyc_requirements", Schemas.Partners);
        builder.HasKey(requirement => requirement.Id);
        builder.Property(requirement => requirement.Capability).HasConversion<string>().HasMaxLength(30);
        builder.Property(requirement => requirement.DocumentType).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(requirement => new { requirement.Capability, requirement.DocumentType }).IsUnique();
    }
}
