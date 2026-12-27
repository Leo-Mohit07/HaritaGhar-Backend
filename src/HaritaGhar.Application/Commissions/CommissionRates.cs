using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Commissions;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Commissions;

public sealed record CommissionRateResponse(
    Guid Id, string PartnerType, decimal RatePercent, DateTime EffectiveFromUtc, bool IsInForce, Guid CreatedBy, DateTime CreatedAtUtc)
{
    public static CommissionRateResponse From(CommissionRate rate, bool isInForce) => new(
        rate.Id, rate.Capability.ToString(), rate.RateBasisPoints / 100m, rate.EffectiveFromUtc, isInForce, rate.CreatedBy, rate.CreatedAtUtc);
}

public sealed record ListCommissionRatesQuery : IQuery<IReadOnlyList<CommissionRateResponse>>;

public sealed record AddCommissionRateCommand(PartnerCapabilities PartnerType, decimal RatePercent, DateTimeOffset? EffectiveFrom)
    : ICommand<CommissionRateResponse>;

public sealed record WithdrawCommissionRateCommand(Guid Id) : ICommand;

internal sealed class AddCommissionRateCommandValidator : AbstractValidator<AddCommissionRateCommand>
{
    public AddCommissionRateCommandValidator()
    {
        RuleFor(command => command.PartnerType).Must(type => KycPolicy.PartnerTypes.Contains(type)).WithMessage("Choose exactly one partner type.");
        RuleFor(command => command.RatePercent).InclusiveBetween(0m, CommissionRate.MaxRateBasisPoints / 100m)
            .Must(rate => decimal.Round(rate, 2) == rate).WithMessage("Commission can have at most two decimal places.");
    }
}

internal sealed class CommissionRateHandlers(
    ICommissionRateRepository commissionRateRepository, ICurrentUser currentUser, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    : IQueryHandler<ListCommissionRatesQuery, IReadOnlyList<CommissionRateResponse>>,
      ICommandHandler<AddCommissionRateCommand, CommissionRateResponse>,
      ICommandHandler<WithdrawCommissionRateCommand>
{
    public async Task<Result<IReadOnlyList<CommissionRateResponse>>> Handle(ListCommissionRatesQuery query, CancellationToken cancellationToken)
    {
        var rates = await commissionRateRepository.ListAsync(cancellationToken);
        var inForce = rates.Where(rate => rate.EffectiveFromUtc <= Now)
            .GroupBy(rate => rate.Capability)
            .Select(group => group.MaxBy(rate => rate.EffectiveFromUtc)!.Id)
            .ToHashSet();

        return rates.Select(rate => CommissionRateResponse.From(rate, inForce.Contains(rate.Id))).ToArray();
    }

    public async Task<Result<CommissionRateResponse>> Handle(AddCommissionRateCommand command, CancellationToken cancellationToken)
    {
        var nowUtc = Now;
        var rate = CommissionRate.Create(
            command.PartnerType, (int)(command.RatePercent * 100m), command.EffectiveFrom?.UtcDateTime, currentUser.UserId, nowUtc);
        if (rate.IsFailure)
        {
            return rate.Error;
        }

        if (await commissionRateRepository.StartExistsAsync(command.PartnerType, rate.Value.EffectiveFromUtc, cancellationToken))
        {
            return CommissionErrors.StartTaken;
        }

        commissionRateRepository.Add(rate.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CommissionRateResponse.From(rate.Value, rate.Value.EffectiveFromUtc <= nowUtc);
    }

    public async Task<Result> Handle(WithdrawCommissionRateCommand command, CancellationToken cancellationToken)
    {
        var rate = await commissionRateRepository.GetAsync(command.Id, cancellationToken);
        if (rate is null)
        {
            return CommissionErrors.NotFound;
        }

        var allowed = rate.EnsureCanWithdraw(Now);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        commissionRateRepository.Remove(rate);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;
}
