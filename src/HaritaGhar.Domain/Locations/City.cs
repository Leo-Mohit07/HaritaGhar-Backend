using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Locations;

// A city is its own aggregate rather than a child of State so that adding the hundredth city does
// not load and rewrite the whole state, and so other modules can reference a city by id directly.
public sealed class City : AggregateRoot
{
    public const int NameMaxLength = 100;

    // Generous on purpose: farms and outskirts count as the nearest city, and a false refusal costs a sale.
    public const double MaxDistanceFromCentreKm = 100;

    private City(Guid id, Guid stateId, Guid? districtId, string name, GeoCoordinate? centre)
        : base(id)
    {
        StateId = stateId;
        DistrictId = districtId;
        Name = name;
        Centre = centre;
        IsActive = true;
    }

    private City()
    {
    }

    public Guid StateId { get; private set; }

    // Null only for cities added before districts existed.
    public Guid? DistrictId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    // Used to show a sensible map position and to pick the nearest serviceable city for a pin drop.
    public GeoCoordinate? Centre { get; private set; }

    public bool IsActive { get; private set; }

    public static City Create(Guid stateId, Guid? districtId, string name, GeoCoordinate? centre) =>
        new(Guid.CreateVersion7(), stateId, districtId, name.Trim(), centre);

    public void Update(string name, Guid? districtId)
    {
        Name = name.Trim();
        DistrictId = districtId;
    }

    // Tells a mistaken city apart from a real one. A city without a centre cannot be checked, so it passes.
    public bool CouldContain(GeoCoordinate location) =>
        Centre is null || Centre.DistanceInKilometresTo(location) <= MaxDistanceFromCentreKm;

    public void SetActive(bool isActive) => IsActive = isActive;
}
