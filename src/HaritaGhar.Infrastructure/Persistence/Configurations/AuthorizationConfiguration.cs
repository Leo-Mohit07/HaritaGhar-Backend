using HaritaGhar.Domain.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("permissions", Schemas.Identity);
        builder.HasKey(permission => permission.Id);
        builder.Property(permission => permission.Code).HasMaxLength(Permission.CodeMaxLength).IsRequired();
        builder.Property(permission => permission.Description).HasMaxLength(Permission.DescriptionMaxLength).IsRequired();
        builder.HasIndex(permission => permission.Code).IsUnique();
    }
}

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles", Schemas.Identity);
        builder.HasKey(role => role.Id);
        builder.Property(role => role.Name).HasMaxLength(Role.NameMaxLength).IsRequired();
        builder.Property(role => role.Description).HasMaxLength(Role.DescriptionMaxLength).IsRequired();
        builder.HasIndex(role => role.Name).IsUnique();
        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasMany(role => role.Grants).WithOne().HasForeignKey(grant => grant.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(role => role.Grants).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permissions", Schemas.Identity);
        builder.HasKey(grant => grant.Id);
        builder.Property(grant => grant.Id).ValueGeneratedNever();
        builder.Property(grant => grant.PermissionCode).HasMaxLength(Permission.CodeMaxLength).IsRequired();
        builder.HasIndex(grant => new { grant.RoleId, grant.PermissionCode }).IsUnique();

        // Same module, so a real foreign key is safe: a permission cannot be deleted while a role holds it.
        builder.HasOne<Permission>().WithMany().HasForeignKey(grant => grant.PermissionCode)
            .HasPrincipalKey(permission => permission.Code).OnDelete(DeleteBehavior.Restrict);
    }
}
