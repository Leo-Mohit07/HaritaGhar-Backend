using HaritaGhar.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal static class GeoCoordinateMapping
{
    // numeric(9,6) keeps six decimal places (about 11 cm) and overrides the global decimal(18,4)
    // convention, which would otherwise round coordinates to roughly 11 metres.
    public static void MapCoordinate(this ComplexPropertyBuilder<GeoCoordinate> builder, string prefix)
    {
        builder.Property(coordinate => coordinate.Latitude)
            .HasColumnName($"{prefix}_latitude")
            .HasPrecision(GeoCoordinate.Precision, GeoCoordinate.Scale);

        builder.Property(coordinate => coordinate.Longitude)
            .HasColumnName($"{prefix}_longitude")
            .HasPrecision(GeoCoordinate.Precision, GeoCoordinate.Scale);
    }
}
