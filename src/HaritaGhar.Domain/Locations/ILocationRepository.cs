namespace HaritaGhar.Domain.Locations;

public interface ILocationRepository
{
    Task<State?> GetStateAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> StateCodeExistsAsync(string code, CancellationToken cancellationToken = default);

    Task<City?> GetCityAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> CityNameExistsAsync(Guid stateId, string name, CancellationToken cancellationToken = default);

    void Add(State state);

    void Add(City city);
}
