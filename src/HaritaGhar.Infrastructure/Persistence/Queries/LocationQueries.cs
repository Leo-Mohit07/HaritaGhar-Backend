using HaritaGhar.Application.Locations;
using HaritaGhar.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Queries;

internal sealed class LocationQueries(ApplicationDbContext dbContext) : ILocationQueries
{
    public async Task<IReadOnlyList<StateResponse>> ListStatesAsync(bool includeInactive, CancellationToken cancellationToken = default) =>
        await dbContext.Set<State>().AsNoTracking()
            .Where(state => includeInactive || state.IsActive)
            .OrderBy(state => state.Name)
            .Select(state => new StateResponse(state.Id, state.Name, state.Code, state.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CityResponse>> ListCitiesAsync(Guid stateId, bool includeInactive, CancellationToken cancellationToken = default) =>
        await dbContext.Set<City>().AsNoTracking()
            .Where(city => city.StateId == stateId && (includeInactive || city.IsActive))
            .OrderBy(city => city.Name)
            .Select(city => new CityResponse(
                city.Id,
                city.StateId,
                city.Name,
                city.Centre == null ? null : city.Centre.Latitude,
                city.Centre == null ? null : city.Centre.Longitude,
                city.IsActive))
            .ToListAsync(cancellationToken);
}
