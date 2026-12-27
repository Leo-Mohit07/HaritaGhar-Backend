using HaritaGhar.Domain.Locations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class StateConfiguration : IEntityTypeConfiguration<State>
{
    public void Configure(EntityTypeBuilder<State> builder)
    {
        builder.ToTable("states", Schemas.Locations);
        builder.HasKey(state => state.Id);
        builder.Property(state => state.Name).HasMaxLength(State.NameMaxLength).IsRequired();
        builder.Property(state => state.Code).HasMaxLength(State.CodeMaxLength).IsRequired();
        builder.Property(state => state.GstCode).HasMaxLength(State.GstCodeLength);
        builder.HasIndex(state => state.Code).IsUnique();
        builder.HasIndex(state => state.GstCode).IsUnique();
    }
}

internal sealed class DistrictConfiguration : IEntityTypeConfiguration<District>
{
    public void Configure(EntityTypeBuilder<District> builder)
    {
        builder.ToTable("districts", Schemas.Locations);
        builder.HasKey(district => district.Id);
        builder.Property(district => district.Name).HasMaxLength(District.NameMaxLength).IsRequired();
        builder.HasOne<State>().WithMany().HasForeignKey(district => district.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(district => new { district.StateId, district.Name }).IsUnique();
        builder.HasIndex(district => district.LgdCode).IsUnique();
    }
}

internal sealed class PostalCodeAreaConfiguration : IEntityTypeConfiguration<PostalCodeArea>
{
    public void Configure(EntityTypeBuilder<PostalCodeArea> builder)
    {
        builder.ToTable("postal_code_areas", Schemas.Locations);
        builder.HasKey(area => area.Id);
        builder.Property(area => area.Code).HasMaxLength(PostalCodeArea.CodeLength).IsRequired();
        builder.ComplexProperty(area => area.Centre, centre => centre.MapCoordinate("centre"));
        builder.HasOne<District>().WithMany().HasForeignKey(area => area.DistrictId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(area => new { area.Code, area.DistrictId }).IsUnique();
    }
}

internal sealed class CityConfiguration : IEntityTypeConfiguration<City>
{
    public void Configure(EntityTypeBuilder<City> builder)
    {
        builder.ToTable("cities", Schemas.Locations);
        builder.HasKey(city => city.Id);
        builder.Property(city => city.Name).HasMaxLength(City.NameMaxLength).IsRequired();
        builder.ComplexProperty(city => city.Centre, centre => centre.MapCoordinate("centre"));

        // Inside the locations module a real foreign key is fine; both tables are owned by the same module.
        builder.HasOne<State>().WithMany().HasForeignKey(city => city.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<District>().WithMany().HasForeignKey(city => city.DistrictId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(city => new { city.StateId, city.Name }).IsUnique();
    }
}
