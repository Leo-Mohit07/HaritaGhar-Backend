using FluentValidation;
using HaritaGhar.Application.Abstractions.Caching;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Locations;
using Microsoft.Extensions.Caching.Hybrid;

namespace HaritaGhar.Application.Locations;

public sealed record StateResponse(Guid Id, string Name, string Code, string? GstCode, bool IsUnionTerritory, bool IsActive);

public sealed record DistrictResponse(Guid Id, Guid StateId, string Name, int? LgdCode);

public sealed record CityResponse(Guid Id, Guid StateId, Guid? DistrictId, string Name, decimal? Latitude, decimal? Longitude, bool IsActive);

// One entry per district the PIN code reaches into, the likeliest first. Almost all PIN codes have one.
public sealed record PostalCodeResponse(string Code, IReadOnlyList<PostalCodeAreaResponse> Areas);

public sealed record PostalCodeAreaResponse(
    Guid StateId, string StateName, Guid DistrictId, string DistrictName, decimal? Latitude, decimal? Longitude, IReadOnlyList<PostalCodeCityResponse> Cities);

public sealed record PostalCodeCityResponse(Guid Id, string Name);

public sealed record ListStatesQuery(bool IncludeInactive) : IQuery<IReadOnlyList<StateResponse>>;

public sealed record ListCitiesQuery(Guid StateId, Guid? DistrictId, bool IncludeInactive) : IQuery<IReadOnlyList<CityResponse>>;

public sealed record ListDistrictsQuery(Guid StateId) : IQuery<IReadOnlyList<DistrictResponse>>;

public sealed record FindPostalCodeQuery(string Code) : IQuery<PostalCodeResponse>;

public sealed record CreateStateCommand(string Name, string Code, string? GstCode, bool IsUnionTerritory) : ICommand<StateResponse>;

public sealed record RenameStateCommand(Guid StateId, string Name) : ICommand;

public sealed record CreateDistrictCommand(Guid StateId, string Name, int? LgdCode) : ICommand<DistrictResponse>;

public sealed record RenameDistrictCommand(Guid DistrictId, string Name) : ICommand;

public sealed record UpdateCityCommand(Guid CityId, string Name, Guid DistrictId) : ICommand;

public sealed record CreateCityCommand(Guid StateId, Guid DistrictId, string Name, decimal? Latitude, decimal? Longitude) : ICommand<CityResponse>;

public sealed record SetCityActiveCommand(Guid CityId, bool IsActive) : ICommand;

public sealed record SetStateActiveCommand(Guid StateId, bool IsActive) : ICommand;

// Read side for the location dropdowns. These lists are small and read on almost every screen, so
// they are a natural first candidate for caching once Redis is added.
public interface ILocationQueries
{
    Task<IReadOnlyList<StateResponse>> ListStatesAsync(bool includeInactive, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DistrictResponse>> ListDistrictsAsync(Guid stateId, CancellationToken cancellationToken = default);

    Task<PostalCodeResponse?> FindPostalCodeAsync(string code, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CityResponse>> ListCitiesAsync(Guid stateId, Guid? districtId, bool includeInactive, CancellationToken cancellationToken = default);
}

internal sealed class CreateStateCommandValidator : AbstractValidator<CreateStateCommand>
{
    public CreateStateCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(State.NameMaxLength);
        RuleFor(command => command.Code).NotEmpty().MaximumLength(State.CodeMaxLength).Matches("^[A-Za-z]+$");
        RuleFor(command => command.GstCode).Matches("^[0-9]{2}$").WithMessage("GST code must be two digits.");
    }
}

internal sealed class RenameStateCommandValidator : AbstractValidator<RenameStateCommand>
{
    public RenameStateCommandValidator() => RuleFor(command => command.Name).NotEmpty().MaximumLength(State.NameMaxLength);
}

internal sealed class CreateDistrictCommandValidator : AbstractValidator<CreateDistrictCommand>
{
    public CreateDistrictCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(District.NameMaxLength);
        RuleFor(command => command.LgdCode).GreaterThan(0);
    }
}

internal sealed class RenameDistrictCommandValidator : AbstractValidator<RenameDistrictCommand>
{
    public RenameDistrictCommandValidator() => RuleFor(command => command.Name).NotEmpty().MaximumLength(District.NameMaxLength);
}

internal sealed class UpdateCityCommandValidator : AbstractValidator<UpdateCityCommand>
{
    public UpdateCityCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(City.NameMaxLength);
        RuleFor(command => command.DistrictId).NotEmpty();
    }
}

internal sealed class FindPostalCodeQueryValidator : AbstractValidator<FindPostalCodeQuery>
{
    public FindPostalCodeQueryValidator() =>
        RuleFor(query => query.Code).Matches("^[1-9][0-9]{5}$").WithMessage("A PIN code has six digits and does not start with zero.");
}

internal sealed class CreateCityCommandValidator : AbstractValidator<CreateCityCommand>
{
    public CreateCityCommandValidator()
    {
        RuleFor(command => command.StateId).NotEmpty();
        RuleFor(command => command.DistrictId).NotEmpty();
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
      IQueryHandler<ListDistrictsQuery, IReadOnlyList<DistrictResponse>>,
      IQueryHandler<FindPostalCodeQuery, PostalCodeResponse>,
      ICommandHandler<CreateStateCommand, StateResponse>,
      ICommandHandler<RenameStateCommand>,
      ICommandHandler<CreateDistrictCommand, DistrictResponse>,
      ICommandHandler<RenameDistrictCommand>,
      ICommandHandler<UpdateCityCommand>,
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
            $"locations:cities:{query.StateId}:{query.DistrictId}:{query.IncludeInactive}",
            async token => (IReadOnlyList<CityResponse>)[.. await locationQueries.ListCitiesAsync(query.StateId, query.DistrictId, query.IncludeInactive, token)],
            tags: [CacheTags.Locations],
            cancellationToken: cancellationToken));

    public async Task<Result<IReadOnlyList<DistrictResponse>>> Handle(ListDistrictsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await cache.GetOrCreateAsync(
            $"locations:districts:{query.StateId}",
            async token => (IReadOnlyList<DistrictResponse>)[.. await locationQueries.ListDistrictsAsync(query.StateId, token)],
            tags: [CacheTags.Locations],
            cancellationToken: cancellationToken));

    // Not cached: it is one indexed lookup, and caching every PIN code anyone types would fill the memory.
    public async Task<Result<PostalCodeResponse>> Handle(FindPostalCodeQuery query, CancellationToken cancellationToken)
    {
        var postalCode = await locationQueries.FindPostalCodeAsync(query.Code, cancellationToken);
        return postalCode is null ? LocationErrors.PostalCodeNotFound : postalCode;
    }

    public async Task<Result> Handle(RenameStateCommand command, CancellationToken cancellationToken)
    {
        var state = await locationRepository.GetStateAsync(command.StateId, cancellationToken);
        if (state is null)
        {
            return LocationErrors.StateNotFound;
        }

        state.Rename(command.Name);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);
        return Result.Success();
    }

    public async Task<Result<DistrictResponse>> Handle(CreateDistrictCommand command, CancellationToken cancellationToken)
    {
        if (await locationRepository.GetStateAsync(command.StateId, cancellationToken) is null)
        {
            return LocationErrors.StateNotFound;
        }

        if (await locationRepository.DistrictExistsAsync(command.StateId, command.Name.Trim(), command.LgdCode, exceptId: null, cancellationToken))
        {
            return LocationErrors.DistrictTaken;
        }

        var district = District.Create(command.StateId, command.Name, command.LgdCode);
        locationRepository.Add(district);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);
        return new DistrictResponse(district.Id, district.StateId, district.Name, district.LgdCode);
    }

    public async Task<Result> Handle(RenameDistrictCommand command, CancellationToken cancellationToken)
    {
        var district = await locationRepository.GetDistrictAsync(command.DistrictId, cancellationToken);
        if (district is null)
        {
            return LocationErrors.DistrictNotFound;
        }

        if (await locationRepository.DistrictExistsAsync(district.StateId, command.Name.Trim(), lgdCode: null, district.Id, cancellationToken))
        {
            return LocationErrors.DistrictTaken;
        }

        district.Rename(command.Name);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> Handle(UpdateCityCommand command, CancellationToken cancellationToken)
    {
        var city = await locationRepository.GetCityAsync(command.CityId, cancellationToken);
        if (city is null)
        {
            return LocationErrors.CityNotFound;
        }

        // The district must be in the city's own state: moving a city to another state would silently
        // change the GST split for everyone who already has an address there.
        var district = await locationRepository.GetDistrictAsync(command.DistrictId, cancellationToken);
        if (district?.StateId != city.StateId)
        {
            return LocationErrors.DistrictNotFound;
        }

        if (await locationRepository.CityNameExistsAsync(city.StateId, command.Name.Trim(), city.Id, cancellationToken))
        {
            return LocationErrors.CityNameTaken;
        }

        city.Update(command.Name, command.DistrictId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);
        return Result.Success();
    }

    public async Task<Result<StateResponse>> Handle(CreateStateCommand command, CancellationToken cancellationToken)
    {
        if (await locationRepository.StateCodeExistsAsync(command.Code.Trim().ToUpperInvariant(), cancellationToken))
        {
            return LocationErrors.StateCodeTaken;
        }

        if (command.GstCode is not null && await locationRepository.GstCodeExistsAsync(command.GstCode, cancellationToken))
        {
            return LocationErrors.GstCodeTaken;
        }

        var state = State.Create(command.Name, command.Code, command.GstCode, command.IsUnionTerritory);
        locationRepository.Add(state);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);

        return new StateResponse(state.Id, state.Name, state.Code, state.GstCode, state.IsUnionTerritory, state.IsActive);
    }

    public async Task<Result<CityResponse>> Handle(CreateCityCommand command, CancellationToken cancellationToken)
    {
        if (await locationRepository.GetStateAsync(command.StateId, cancellationToken) is null)
        {
            return LocationErrors.StateNotFound;
        }

        var district = await locationRepository.GetDistrictAsync(command.DistrictId, cancellationToken);
        if (district?.StateId != command.StateId)
        {
            return LocationErrors.DistrictNotFound;
        }

        if (await locationRepository.CityNameExistsAsync(command.StateId, command.Name.Trim(), exceptId: null, cancellationToken))
        {
            return LocationErrors.CityNameTaken;
        }

        var centre = command.Latitude is { } latitude && command.Longitude is { } longitude
            ? GeoCoordinate.Create(latitude, longitude).Value
            : null;

        var city = City.Create(command.StateId, command.DistrictId, command.Name, centre);
        locationRepository.Add(city);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.Locations, cancellationToken);

        return new CityResponse(city.Id, city.StateId, city.DistrictId, city.Name, centre?.Latitude, centre?.Longitude, city.IsActive);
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
