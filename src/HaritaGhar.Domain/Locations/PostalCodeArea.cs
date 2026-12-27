using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Locations;

// The part of a PIN code that lies in one district. Most PIN codes have one row; the ones that cross a
// district or state border have several.
public sealed class PostalCodeArea : Entity
{
    public const int CodeLength = 6;

    private PostalCodeArea()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public Guid DistrictId { get; private set; }

    // How many of the PIN code's post offices are in this district, used to list the likelier one first.
    public int PostOffices { get; private set; }

    public GeoCoordinate? Centre { get; private set; }
}
