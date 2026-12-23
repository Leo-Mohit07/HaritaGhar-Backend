using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Customers;
using HaritaGhar.Contracts.Customers;
using HaritaGhar.Domain.Customers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

// Everything here acts on the caller's own profile ("me"), so there is no customer id in the route
// for a client to tamper with.
[Route("api/v1/customers/me")]
[Authorize(Policy = AuthorizationPolicies.Customer)]
public sealed class CustomersController(ISender sender) : ApiControllerBase(sender)
{
    [HttpPost]
    [ProducesResponseType<CustomerProfileResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateCustomerProfileRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new CreateCustomerProfileCommand(request.FullName), cancellationToken), "/api/v1/customers/me");

    [HttpGet]
    [ProducesResponseType<CustomerProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new GetMyCustomerProfileQuery(), cancellationToken));

    [HttpPut]
    [ProducesResponseType<CustomerProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(UpdateCustomerProfileRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(
            new UpdateCustomerProfileCommand(request.FullName, request.Email, request.ProfilePhotoUrl, ParseEnum<PreferredLanguage>(request.PreferredLanguage)),
            cancellationToken));

    [HttpPost("addresses")]
    [ProducesResponseType<CustomerAddressResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> AddAddress(AddressRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new AddCustomerAddressCommand(ToInput(request), request.MakeDefault), cancellationToken), "/api/v1/customers/me");

    [HttpPut("addresses/{addressId:guid}")]
    [ProducesResponseType<CustomerAddressResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateAddress(Guid addressId, AddressRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new UpdateCustomerAddressCommand(addressId, ToInput(request)), cancellationToken));

    [HttpDelete("addresses/{addressId:guid}")]
    public async Task<IActionResult> RemoveAddress(Guid addressId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new RemoveCustomerAddressCommand(addressId), cancellationToken));

    [HttpPost("addresses/{addressId:guid}/default")]
    public async Task<IActionResult> SetDefaultAddress(Guid addressId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SetDefaultCustomerAddressCommand(addressId), cancellationToken));

    private static AddressInput ToInput(AddressRequest request) => new(
        request.Label,
        ParseEnum<AddressType>(request.Type),
        request.Line1,
        request.Line2,
        request.Landmark,
        request.City,
        request.CityId,
        request.PostalCode,
        request.Latitude,
        request.Longitude);
}
