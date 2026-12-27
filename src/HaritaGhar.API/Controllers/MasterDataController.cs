using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.MasterData;
using HaritaGhar.Contracts.MasterData;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.MasterData;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

// Public, because the apps need these lists for filters and forms before anyone has signed in.
[Route("api/v1/master-data/{list}")]
[AllowAnonymous]
public sealed class MasterDataController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<MasterItemResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(string list, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListMasterItemsQuery(ParseList(list), IncludeInactive: false), cancellationToken));

    // URLs use dashes ("equipment-types") while the enum cannot.
    internal static MasterList ParseList(string list) => ParseEnum<MasterList>(list.Replace("-", string.Empty));
}

[Route("api/v1/admin/master-data/{list}")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.MasterDataManage)]
public sealed class AdminMasterDataController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<MasterItemResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(string list, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListMasterItemsQuery(MasterDataController.ParseList(list), IncludeInactive: true), cancellationToken));

    [HttpPost]
    [ProducesResponseType<MasterItemResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(string list, CreateMasterItemRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(new CreateMasterItemCommand(MasterDataController.ParseList(list), request.Code, ToInput(request.Item)), cancellationToken),
            $"/api/v1/master-data/{list}");

    [HttpPut("{code}")]
    [ProducesResponseType<MasterItemResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(string list, string code, SaveMasterItemRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new UpdateMasterItemCommand(MasterDataController.ParseList(list), code, ToInput(request)), cancellationToken));

    [HttpPut("{code}/active")]
    public async Task<IActionResult> SetActive(string list, string code, SetMasterItemActiveRequest request, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new SetMasterItemActiveCommand(MasterDataController.ParseList(list), code, request.IsActive), cancellationToken));

    private static MasterItemInput ToInput(SaveMasterItemRequest request) => new(
        request.Name, request.Translations ?? new Dictionary<string, string>(), request.Group, request.ImageUrl, request.SortOrder);
}
