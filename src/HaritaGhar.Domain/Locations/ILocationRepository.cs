namespace HaritaGhar.Domain.Locations;

public interface ILocationRepository
{
    Task<State?> GetStateAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> StateCodeExistsAsync(string code, CancellationToken cancellationToken = default);

    Task<bool> GstCodeExistsAsync(string gstCode, CancellationToken cancellationToken = default);

    Task<District?> GetDistrictAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> DistrictExistsAsync(Guid stateId, string name, int? lgdCode, Guid? exceptId, CancellationToken cancellationToken = default);

    Task<City?> GetCityAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> CityNameExistsAsync(Guid stateId, string name, Guid? exceptId, CancellationToken cancellationToken = default);

    // Empty for a PIN code we do not know. More than one state for the few that cross a border.
    Task<IReadOnlyList<Guid>> ListStatesForPostalCodeAsync(string postalCode, CancellationToken cancellationToken = default);

    void Add(State state);

    void Add(District district);

    void Add(City city);
}
