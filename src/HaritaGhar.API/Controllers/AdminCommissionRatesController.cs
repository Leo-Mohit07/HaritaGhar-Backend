using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application.Commissions;
using HaritaGhar.Contracts.Commissions;
using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Partners;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Controllers;

[Route("api/v1/admin/commission-rates")]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[HasPermission(Permissions.CommissionManage)]
public sealed class AdminCommissionRatesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CommissionRateResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new ListCommissionRatesQuery(), cancellationToken));

    [HttpPost]
    [ProducesResponseType<CommissionRateResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Add(AddCommissionRateRequest request, CancellationToken cancellationToken) =>
        Created(await Sender.Send(
            new AddCommissionRateCommand(ParseEnum<PartnerCapabilities>(request.PartnerType), request.RatePercent, request.EffectiveFrom), cancellationToken),
            "/api/v1/admin/commission-rates");

    // Only a rate that has not started yet can be taken back.
    [HttpDelete("{rateId:guid}")]
    public async Task<IActionResult> Withdraw(Guid rateId, CancellationToken cancellationToken) =>
        FromResult(await Sender.Send(new WithdrawCommissionRateCommand(rateId), cancellationToken));
}
