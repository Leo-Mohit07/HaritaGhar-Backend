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
            .Select(state => new StateResponse(state.Id, state.Name, state.Code, state.GstCode, state.IsUnionTerritory, state.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DistrictResponse>> ListDistrictsAsync(Guid stateId, CancellationToken cancellationToken = default) =>
        await dbContext.Set<District>().AsNoTracking()
            .Where(district => district.StateId == stateId)
            .OrderBy(district => district.Name)
            .Select(district => new DistrictResponse(district.Id, district.StateId, district.Name, district.LgdCode))
            .ToListAsync(cancellationToken);

    public async Task<PostalCodeResponse?> FindPostalCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var areas = await (
            from area in dbContext.Set<PostalCodeArea>().AsNoTracking()
            join district in dbContext.Set<District>() on area.DistrictId equals district.Id
            join state in dbContext.Set<State>() on district.StateId equals state.Id
            where area.Code == code && state.IsActive
            orderby area.PostOffices descending, district.Name
            select new { State = state, District = district, area.Centre })
            .ToListAsync(cancellationToken);

        if (areas.Count == 0)
        {
            return null;
        }

        Guid?[] districtIds = [.. areas.Select(area => (Guid?)area.District.Id)];
        var cities = (await dbContext.Set<City>().AsNoTracking()
            .Where(city => city.IsActive && districtIds.Contains(city.DistrictId))
            .OrderBy(city => city.Name)
            .Select(city => new { city.DistrictId, City = new PostalCodeCityResponse(city.Id, city.Name) })
            .ToListAsync(cancellationToken))
            .ToLookup(row => row.DistrictId, row => row.City);

        return new PostalCodeResponse(code, [.. areas.Select(area => new PostalCodeAreaResponse(
            area.State.Id,
            area.State.Name,
            area.District.Id,
            area.District.Name,
            area.Centre?.Latitude,
            area.Centre?.Longitude,
            [.. cities[area.District.Id]]))]);
    }

    public async Task<IReadOnlyList<CityResponse>> ListCitiesAsync(Guid stateId, Guid? districtId, bool includeInactive, CancellationToken cancellationToken = default) =>
        await dbContext.Set<City>().AsNoTracking()
            .Where(city => city.StateId == stateId && (districtId == null || city.DistrictId == districtId) && (includeInactive || city.IsActive))
            .OrderBy(city => city.Name)
            .Select(city => new CityResponse(
                city.Id,
                city.StateId,
                city.DistrictId,
                city.Name,
                city.Centre == null ? null : city.Centre.Latitude,
                city.Centre == null ? null : city.Centre.Longitude,
                city.IsActive))
            .ToListAsync(cancellationToken);
}
