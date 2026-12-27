using HaritaGhar.Domain.Locations;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class LocationRepository(ApplicationDbContext dbContext) : ILocationRepository
{
    public Task<State?> GetStateAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<State>().FirstOrDefaultAsync(state => state.Id == id, cancellationToken);

    public Task<bool> StateCodeExistsAsync(string code, CancellationToken cancellationToken = default) =>
        dbContext.Set<State>().AnyAsync(state => state.Code == code, cancellationToken);

    public Task<bool> GstCodeExistsAsync(string gstCode, CancellationToken cancellationToken = default) =>
        dbContext.Set<State>().AnyAsync(state => state.GstCode == gstCode, cancellationToken);

    public Task<District?> GetDistrictAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<District>().FirstOrDefaultAsync(district => district.Id == id, cancellationToken);

    public Task<bool> DistrictExistsAsync(Guid stateId, string name, int? lgdCode, Guid? exceptId, CancellationToken cancellationToken = default) =>
        dbContext.Set<District>().AnyAsync(district =>
            district.Id != exceptId
            && ((district.StateId == stateId && district.Name.ToLower() == name.ToLower()) || (lgdCode != null && district.LgdCode == lgdCode)),
            cancellationToken);

    public Task<City?> GetCityAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Set<City>().FirstOrDefaultAsync(city => city.Id == id, cancellationToken);

    // Case-insensitive so "Pune" and "pune" cannot both be created under the same state.
    public Task<bool> CityNameExistsAsync(Guid stateId, string name, Guid? exceptId, CancellationToken cancellationToken = default) =>
        dbContext.Set<City>().AnyAsync(city => city.Id != exceptId && city.StateId == stateId && city.Name.ToLower() == name.ToLower(), cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListStatesForPostalCodeAsync(string postalCode, CancellationToken cancellationToken = default) =>
        await dbContext.Set<PostalCodeArea>()
            .Where(area => area.Code == postalCode)
            .Join(dbContext.Set<District>(), area => area.DistrictId, district => district.Id, (_, district) => district.StateId)
            .Distinct()
            .ToListAsync(cancellationToken);

    public void Add(State state) => dbContext.Set<State>().Add(state);

    public void Add(District district) => dbContext.Set<District>().Add(district);

    public void Add(City city) => dbContext.Set<City>().Add(city);
}
