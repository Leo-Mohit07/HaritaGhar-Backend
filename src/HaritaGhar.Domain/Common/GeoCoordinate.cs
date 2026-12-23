namespace HaritaGhar.Domain.Common;

// Delivery addresses, farm plots and rental pickup points all need a location. We keep decimals
// rather than doubles so a coordinate saved and read back is bit for bit identical, which matters
// when coordinates are compared or used as part of a uniqueness rule. Six decimal places is about
// 11 centimetres, which is more than enough for a doorstep or a field boundary.
public sealed class GeoCoordinate : ValueObject
{
    public const int Precision = 9;
    public const int Scale = 6;

    private GeoCoordinate(decimal latitude, decimal longitude)
    {
        Latitude = latitude;
        Longitude = longitude;
    }

    public decimal Latitude { get; }

    public decimal Longitude { get; }

    public static Result<GeoCoordinate> Create(decimal latitude, decimal longitude)
    {
        if (latitude is < -90m or > 90m)
        {
            return Error.Validation("GeoCoordinate.InvalidLatitude", "Latitude must be between -90 and 90.");
        }

        if (longitude is < -180m or > 180m)
        {
            return Error.Validation("GeoCoordinate.InvalidLongitude", "Longitude must be between -180 and 180.");
        }

        return new GeoCoordinate(
            decimal.Round(latitude, Scale, MidpointRounding.AwayFromZero),
            decimal.Round(longitude, Scale, MidpointRounding.AwayFromZero));
    }

    // Great circle distance in kilometres. Good enough for "nearest nursery" style ranking; proper
    // routing distance belongs to a maps provider, not the domain.
    public double DistanceInKilometresTo(GeoCoordinate other)
    {
        const double earthRadiusKm = 6371.0088;

        var lat1 = DegreesToRadians((double)Latitude);
        var lat2 = DegreesToRadians((double)other.Latitude);
        var deltaLat = DegreesToRadians((double)(other.Latitude - Latitude));
        var deltaLon = DegreesToRadians((double)(other.Longitude - Longitude));

        var a = Math.Sin(deltaLat / 2) * Math.Sin(deltaLat / 2)
                + Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(deltaLon / 2) * Math.Sin(deltaLon / 2);

        return earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180d;

    protected override IEnumerable<object?> GetAtomicValues()
    {
        yield return Latitude;
        yield return Longitude;
    }
}
