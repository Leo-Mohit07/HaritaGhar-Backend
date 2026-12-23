using HaritaGhar.Domain.Authorization;
using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Locations;
using HaritaGhar.Contracts.Locations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

// Public read endpoints: the app needs the state and city lists before the user has signed in.
[Route("api/v1/locations")]
[AllowAnonymous]
public sealed class LocationsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet("states")]
    [ProducesResponseType<IReadOnlyList<StateResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListStates(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListStatesQuery(IncludeInactive: false), cancellationToken));

    [HttpGet("states/{stateId:guid}/cities")]
    [ProducesResponseType<IReadOnlyList<CityResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListCities(Guid stateId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListCitiesQuery(stateId, IncludeInactive: false), cancellationToken));
}

[Route("api/v1/admin/locations")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.LocationsManage)]
public sealed class AdminLocationsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet("states")]
    public async Task<IActionResult> ListStates(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListStatesQuery(IncludeInactive: true), cancellationToken));

    [HttpPost("states")]
    [ProducesResponseType<StateResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateState(CreateStateRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new CreateStateCommand(request.Name, request.Code), cancellationToken), "/api/v1/locations/states");

    [HttpPut("states/{stateId:guid}/active")]
    public async Task<IActionResult> SetStateActive(Guid stateId, SetActiveRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SetStateActiveCommand(stateId, request.IsActive), cancellationToken));

    [HttpGet("states/{stateId:guid}/cities")]
    public async Task<IActionResult> ListCities(Guid stateId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListCitiesQuery(stateId, IncludeInactive: true), cancellationToken));

    [HttpPost("states/{stateId:guid}/cities")]
    [ProducesResponseType<CityResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateCity(Guid stateId, CreateCityRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new CreateCityCommand(stateId, request.Name, request.Latitude, request.Longitude), cancellationToken),
            $"/api/v1/locations/states/{stateId}/cities");

    [HttpPut("cities/{cityId:guid}/active")]
    public async Task<IActionResult> SetCityActive(Guid cityId, SetActiveRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SetCityActiveCommand(cityId, request.IsActive), cancellationToken));
}
