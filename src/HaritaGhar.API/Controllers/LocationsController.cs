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

    [HttpGet("states/{stateId:guid}/districts")]
    [ProducesResponseType<IReadOnlyList<DistrictResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListDistricts(Guid stateId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListDistrictsQuery(stateId), cancellationToken));

    [HttpGet("states/{stateId:guid}/cities")]
    [ProducesResponseType<IReadOnlyList<CityResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListCities(Guid stateId, [FromQuery] Guid? districtId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListCitiesQuery(stateId, districtId, IncludeInactive: false), cancellationToken));

    // Lets the address form fill in the state and district as soon as the PIN code is typed.
    [HttpGet("postal-codes/{code}")]
    [ProducesResponseType<PostalCodeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> FindPostalCode(string code, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new FindPostalCodeQuery(code), cancellationToken));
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
        Created(await Sender.Send(new CreateStateCommand(request.Name, request.Code, request.GstCode, request.IsUnionTerritory), cancellationToken), "/api/v1/locations/states");

    [HttpPut("states/{stateId:guid}")]
    public async Task<IActionResult> RenameState(Guid stateId, RenameLocationRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new RenameStateCommand(stateId, request.Name), cancellationToken));

    [HttpPost("states/{stateId:guid}/districts")]
    [ProducesResponseType<DistrictResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateDistrict(Guid stateId, CreateDistrictRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new CreateDistrictCommand(stateId, request.Name, request.LgdCode), cancellationToken),
            $"/api/v1/locations/states/{stateId}/districts");

    [HttpPut("districts/{districtId:guid}")]
    public async Task<IActionResult> RenameDistrict(Guid districtId, RenameLocationRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new RenameDistrictCommand(districtId, request.Name), cancellationToken));

    [HttpPut("cities/{cityId:guid}")]
    public async Task<IActionResult> UpdateCity(Guid cityId, UpdateCityRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new UpdateCityCommand(cityId, request.Name, request.DistrictId), cancellationToken));

    [HttpPut("states/{stateId:guid}/active")]
    public async Task<IActionResult> SetStateActive(Guid stateId, SetActiveRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SetStateActiveCommand(stateId, request.IsActive), cancellationToken));

    [HttpGet("states/{stateId:guid}/cities")]
    public async Task<IActionResult> ListCities(Guid stateId, [FromQuery] Guid? districtId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListCitiesQuery(stateId, districtId, IncludeInactive: true), cancellationToken));

    [HttpPost("states/{stateId:guid}/cities")]
    [ProducesResponseType<CityResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateCity(Guid stateId, CreateCityRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new CreateCityCommand(stateId, request.DistrictId, request.Name, request.Latitude, request.Longitude), cancellationToken),
            $"/api/v1/locations/states/{stateId}/cities");

    [HttpPut("cities/{cityId:guid}/active")]
    public async Task<IActionResult> SetCityActive(Guid cityId, SetActiveRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SetCityActiveCommand(cityId, request.IsActive), cancellationToken));
}
