using FluentValidation;
using HaritaGhar.Application.Abstractions.Caching;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Locations;
using Microsoft.Extensions.Caching.Hybrid;

namespace HaritaGhar.Application.Locations;

public sealed record StateResponse(Guid Id, string Name, string Code, bool IsActive);

public sealed record CityResponse(Guid Id, Guid StateId, string Name, decimal? Latitude, decimal? Longitude, bool IsActive);

public sealed record ListStatesQuery(bool IncludeInactive) : IQuery<IReadOnlyList<StateResponse>>;

public sealed record ListCitiesQuery(Guid StateId, bool IncludeInactive) : IQuery<IReadOnlyList<CityResponse>>;

public sealed record CreateStateCommand(string Name, string Code) : ICommand<StateResponse>;

public sealed record CreateCityCommand(Guid StateId, string Name, decimal? Latitude, decimal? Longitude) : ICommand<CityResponse>;

public sealed record SetCityActiveCommand(Guid CityId, bool IsActive) : ICommand;

public sealed record SetStateActiveCommand(Guid StateId, bool IsActive) : ICommand;

// Read side for the location dropdowns. These lists are small and read on almost every screen, so
// they are a natural first candidate for caching once Redis is added.
public interface ILocationQueries
{
    Task<IReadOnlyList<StateResponse>> ListStatesAsync(bool includeInactive, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CityResponse>> ListCitiesAsync(Guid stateId, bool includeInactive, CancellationToken cancellationToken = default);
}

internal sealed class CreateStateCommandValidator : AbstractValidator<CreateStateCommand>
{
    public CreateStateCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(State.NameMaxLength);
        RuleFor(command => command.Code).NotEmpty().MaximumLength(State.CodeMaxLength).Matches("^[A-Za-z]+$");
    }
}

internal sealed class CreateCityCommandValidator : AbstractValidator<CreateCityCommand>
{
    public CreateCityCommandValidator()
    {
        RuleFor(command => command.StateId).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(City.NameMaxLength);
        RuleFor(command => command)
            .Must(command => command.Latitude.HasValue == command.Longitude.HasValue)
            .WithName("Centre").WithMessage("Provide both latitude and longitude, or neither.");
        RuleFor(command => command.Latitude).InclusiveBetween(-90m, 90m);
        RuleFor(command => command.Longitude).InclusiveBetween(-180m, 180m);
    }
}

internal sealed class LocationHandlers(ILocationRepository locationRepository, ILocationQueries locationQueries, IUnitOfWork unitOfWork, HybridCache cache)
    : IQueryHandler<ListStatesQuery, IReadOnlyList<StateResponse>>,
      IQueryHandler<ListCitiesQuery, IReadOnlyList<CityResponse>>,
      ICommandHandler<CreateStateCommand, StateResponse>,
      ICommandHandler<CreateCityCommand, CityResponse>,
      ICommandHandler<SetStateActiveCommand>,
      ICommandHandler<SetCityActiveCommand>
{
    // State and city lists are read on almost every screen and change a few times a year, so they are
    // cached and the whole group is dropped whenever an admin edits any of them.
    public async Task<Result<IReadOnlyList<StateResponse>>> Handle(ListStatesQuery query, CancellationToken cancellationToken) =>
        Result.Success(await cache.GetOrCreateAsync(
            $"locations:states:{query.IncludeInactive}",
            async token => (IReadOnlyList<StateResponse>)[.. await locationQueries.ListStatesAsync(query.IncludeInactive, token)],
            tags: [CacheTags.Locations],
            cancellationToken: cancellationToken));

    public async Task<Result<IReadOnlyList<CityResponse>>> Handle(ListCitiesQuery query, CancellationToken cancellationToken) =>
        Result.Success(await cache.GetOrCreateAsync(
            $"locations:cities:{query.StateId}:{query.IncludeInactive}",
            async token => (IReadOnlyList<CityResponse>)[.. await locationQueries.ListCitiesAsync(query.StateId, query.IncludeInactive, token)],
            tags: [CacheTags.Locations],
            cancellationToken: cancellationToken));

    public async Task<Result<StateResponse>> Handle(CreateStateCommand command, CancellationToken cancellationToken)
    {
        if (await locationRepository.StateCodeExistsAsync(command.Code.Trim().ToUpperInvariant(), cancellationToken))
        {
            return LocationErrors.StateCodeTaken;
        }

        var state = State.Create(command.Name, command.Code);
        locationRepository.Add(state);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);

        return new StateResponse(state.Id, state.Name, state.Code, state.IsActive);
    }

    public async Task<Result<CityResponse>> Handle(CreateCityCommand command, CancellationToken cancellationToken)
    {
        if (await locationRepository.GetStateAsync(command.StateId, cancellationToken) is null)
        {
            return LocationErrors.StateNotFound;
        }

        if (await locationRepository.CityNameExistsAsync(command.StateId, command.Name.Trim(), cancellationToken))
        {
            return LocationErrors.CityNameTaken;
        }

        var centre = command.Latitude is { } latitude && command.Longitude is { } longitude
            ? GeoCoordinate.Create(latitude, longitude).Value
            : null;

        var city = City.Create(command.StateId, command.Name, centre);
        locationRepository.Add(city);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);

        return new CityResponse(city.Id, city.StateId, city.Name, centre?.Latitude, centre?.Longitude, city.IsActive);
    }

    public async Task<Result> Handle(SetStateActiveCommand command, CancellationToken cancellationToken)
    {
        var state = await locationRepository.GetStateAsync(command.StateId, cancellationToken);
        if (state is null)
        {
            return LocationErrors.StateNotFound;
        }

        state.SetActive(command.IsActive);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> Handle(SetCityActiveCommand command, CancellationToken cancellationToken)
    {
        var city = await locationRepository.GetCityAsync(command.CityId, cancellationToken);
        if (city is null)
        {
            return LocationErrors.CityNotFound;
        }

        city.SetActive(command.IsActive);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);
        return Result.Success();
    }
}
