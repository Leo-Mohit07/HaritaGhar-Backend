using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Partners;

public sealed record WorkingHoursInput(DayOfWeek Day, TimeOnly Start, TimeOnly End);

public sealed record SetPartnerAvailabilityCommand(bool IsAcceptingWork, IReadOnlyList<WorkingHoursInput> WorkingHours) : ICommand<PartnerProfileResponse>;

internal sealed class SetPartnerAvailabilityCommandValidator : AbstractValidator<SetPartnerAvailabilityCommand>
{
    public SetPartnerAvailabilityCommandValidator()
    {
        RuleFor(command => command.WorkingHours).NotNull()
            .Must(hours => hours.Count <= Partner.MaxWorkingHourBlocks)
            .WithMessage($"At most {Partner.MaxWorkingHourBlocks} blocks of working hours are allowed.");

        RuleForEach(command => command.WorkingHours).ChildRules(block =>
        {
            block.RuleFor(item => item.Day).IsInEnum().WithMessage("Day must be a day name such as Monday.");
            block.RuleFor(item => item.End).GreaterThan(item => item.Start).WithMessage("End time must be after start time.");
        });
    }
}

internal sealed class SetPartnerAvailabilityCommandHandler(
    IPartnerRepository partnerRepository,
    IKycRequirementRepository kycRequirementRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<SetPartnerAvailabilityCommand, PartnerProfileResponse>
{
    public async Task<Result<PartnerProfileResponse>> Handle(SetPartnerAvailabilityCommand command, CancellationToken cancellationToken)
    {
        var partner = await partnerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (partner is null)
        {
            return PartnerErrors.NotFound;
        }

        List<WorkingHours> blocks = [];
        foreach (var input in command.WorkingHours)
        {
            var block = Domain.Partners.WorkingHours.Create(input.Day, input.Start, input.End);
            if (block.IsFailure)
            {
                return block.Error;
            }

            blocks.Add(block.Value);
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var hours = partner.SetWorkingHours(blocks, nowUtc);
        if (hours.IsFailure)
        {
            return hours.Error;
        }

        var accepting = partner.SetAcceptingWork(command.IsAcceptingWork, nowUtc);
        if (accepting.IsFailure)
        {
            return accepting.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PartnerProfileResponse.From(partner, await kycRequirementRepository.GetPolicyAsync(cancellationToken));
    }
}
