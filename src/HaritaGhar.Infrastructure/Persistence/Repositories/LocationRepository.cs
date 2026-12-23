using HaritaGhar.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class LocationRepository(ApplicationDbContext dbContext) : ILocationRepository
{
    public Task<State?> GetStateAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<State>().FirstOrDefaultAsync(state => state.Id == id, cancellationToken);

    public Task<bool> StateCodeExistsAsync(string code, CancellationToken cancellationToken = default) =>
        dbContext.Set<State>().AnyAsync(state => state.Code == code, cancellationToken);

    public Task<City?> GetCityAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<City>().FirstOrDefaultAsync(city => city.Id == id, cancellationToken);

    // Case-insensitive so "Pune" and "pune" cannot both be created under the same state.
    public Task<bool> CityNameExistsAsync(Guid stateId, string name, CancellationToken cancellationToken = default) =>
        dbContext.Set<City>().AnyAsync(city => city.StateId == stateId && city.Name.ToLower() == name.ToLower(), cancellationToken);

    public void Add(State state) => dbContext.Set<State>().Add(state);

    public void Add(City city) => dbContext.Set<City>().Add(city);
}
