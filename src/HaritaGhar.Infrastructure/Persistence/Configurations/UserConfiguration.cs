using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        // The database repeats the rule that staff and marketplace roles never mix, because breaking it would let
        // a phone code open an admin account.
        builder.ToTable("users", Schemas.Identity, table => table.HasCheckConstraint(
            "ck_users_roles",
            "cardinality(roles) > 0 AND (roles <@ ARRAY['Customer','Partner']::text[] OR (cardinality(roles) = 1 AND roles <@ ARRAY['Admin','SuperAdmin']::text[]))"));
        builder.HasKey(user => user.Id);

        builder.Property(user => user.PhoneNumber).HasConversion(ValueConverters.PhoneNumber!).HasMaxLength(PhoneNumber.MaxLength);
        builder.Property(user => user.Email).HasConversion(ValueConverters.Email!).HasMaxLength(Email.MaxLength);
        builder.Property(user => user.PasswordHash).HasMaxLength(100);
        builder.PrimitiveCollection(user => user.Roles).HasColumnType("text[]").ElementType(role => role.HasConversion<string>());
        builder.Property(user => user.Status).HasConversion<string>().HasMaxLength(30);

        builder.Property(user => user.StaffName).HasMaxLength(User.StaffNameMaxLength);
        builder.Property(user => user.ProtectedTotpSecret).HasMaxLength(200);

        // Same module, so a real foreign key: a role cannot disappear while someone still has it.
        builder.HasOne<Role>().WithMany().HasForeignKey(user => user.StaffRoleId).OnDelete(DeleteBehavior.Restrict);

        // Partial unique indexes because admins have no phone and customers have no email; a plain unique
        // index would treat every NULL as a duplicate on some databases and is unclear on intent.
        builder.HasIndex(user => user.PhoneNumber).IsUnique().HasFilter("phone_number IS NOT NULL");
        builder.HasIndex(user => user.Email).IsUnique().HasFilter("email IS NOT NULL");

        // xmin turns concurrent sign-ins on the same account into a clean 409 instead of one request
        // silently overwriting the other's session changes.
        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasMany(user => user.RefreshTokens).WithOne().HasForeignKey(token => token.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(user => user.RefreshTokens).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(user => user.Devices).WithOne().HasForeignKey(device => device.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(user => user.Devices).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(user => user.IsAdmin);
        builder.Ignore(user => user.IsSuperAdmin);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens", Schemas.Identity);
        builder.HasKey(token => token.Id);
        builder.Property(token => token.Id).ValueGeneratedNever();

        builder.Property(token => token.TokenHash).HasMaxLength(64).IsRequired();
        builder.Property(token => token.DeviceFingerprint).HasMaxLength(Device.FingerprintMaxLength).IsRequired();
        builder.Property(token => token.IpAddress).HasMaxLength(45).IsRequired();

        // Every refresh call looks a user up by token hash, so this index is on the hot path.
        builder.HasIndex(token => token.TokenHash).IsUnique();

        builder.Ignore(token => token.IsRevoked);
    }
}

internal sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.ToTable("devices", Schemas.Identity);
        builder.HasKey(device => device.Id);
        builder.Property(device => device.Id).ValueGeneratedNever();

        builder.Property(device => device.Fingerprint).HasMaxLength(Device.FingerprintMaxLength).IsRequired();
        builder.Property(device => device.Platform).HasConversion<string>().HasMaxLength(20);
        builder.Property(device => device.PushToken).HasMaxLength(500);
        builder.Property(device => device.AppVersion).HasMaxLength(50);

        builder.HasIndex(device => new { device.UserId, device.Fingerprint }).IsUnique();
    }
}

internal sealed class OtpRequestConfiguration : IEntityTypeConfiguration<OtpRequest>
{
    public void Configure(EntityTypeBuilder<OtpRequest> builder)
    {
        builder.ToTable("otp_requests", Schemas.Identity);
        builder.HasKey(otp => otp.Id);

        builder.Property(otp => otp.PhoneNumber).HasConversion(ValueConverters.PhoneNumber).HasMaxLength(PhoneNumber.MaxLength).IsRequired();
        builder.Property(otp => otp.CodeHash)
            .HasConversion(hash => hash.Hash, value => HashedSecret.FromPersisted(value))
            .HasMaxLength(64)
            .IsRequired();
        builder.Property(otp => otp.Purpose).HasConversion<string>().HasMaxLength(20);
        builder.Property(otp => otp.Channel).HasConversion<string>().HasMaxLength(20);
        builder.Property(otp => otp.IpAddress).HasMaxLength(45).IsRequired();

        // Prevents two parallel verify calls from both consuming the same code.
        builder.Property<uint>("xmin").IsRowVersion();

        // Supports the rate limit query: "how many codes did this number get in the last N minutes".
        builder.HasIndex(otp => new { otp.PhoneNumber, otp.CreatedAtUtc });

        builder.Ignore(otp => otp.IsVerified);
        builder.Ignore(otp => otp.IsExhausted);
    }
}
