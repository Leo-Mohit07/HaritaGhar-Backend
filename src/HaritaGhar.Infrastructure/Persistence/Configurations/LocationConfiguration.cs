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
        builder.HasIndex(state => state.Code).IsUnique();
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
        builder.HasIndex(city => new { city.StateId, city.Name }).IsUnique();
    }
}
