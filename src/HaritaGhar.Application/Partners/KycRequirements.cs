using FluentValidation;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Partners;

public sealed record KycRequirementResponse(string PartnerType, IReadOnlyList<string> RequiredDocuments);

public sealed record ListKycRequirementsQuery : IQuery<IReadOnlyList<KycRequirementResponse>>;

public sealed record SetKycRequirementsCommand(PartnerCapabilities PartnerType, IReadOnlyList<DocumentType> Documents) : ICommand;

internal sealed class SetKycRequirementsCommandValidator : AbstractValidator<SetKycRequirementsCommand>
{
    public SetKycRequirementsCommandValidator()
    {
        RuleFor(command => command.PartnerType).Must(type => KycPolicy.PartnerTypes.Contains(type)).WithMessage("Choose exactly one partner type.");

        // An empty list would let people start selling without showing any papers at all.
        RuleFor(command => command.Documents).NotEmpty().WithMessage("Require at least one document.");
        RuleForEach(command => command.Documents).IsInEnum();
    }
}

// New rules apply the next time a partner is activated or reinstated. Partners who are already active
// stay active, so tightening a rule cannot close every shop at once.
internal sealed class KycRequirementHandlers(IKycRequirementRepository kycRequirementRepository, IUnitOfWork unitOfWork)
    : IQueryHandler<ListKycRequirementsQuery, IReadOnlyList<KycRequirementResponse>>,
      ICommandHandler<SetKycRequirementsCommand>
{
    public async Task<Result<IReadOnlyList<KycRequirementResponse>>> Handle(ListKycRequirementsQuery query, CancellationToken cancellationToken)
    {
        var policy = await kycRequirementRepository.GetPolicyAsync(cancellationToken);
        return KycPolicy.PartnerTypes
            .Select(type => new KycRequirementResponse(type.ToString(), [.. policy.RequiredFor(type).Select(document => document.ToString())]))
            .ToArray();
    }

    public async Task<Result> Handle(SetKycRequirementsCommand command, CancellationToken cancellationToken)
    {
        var current = await kycRequirementRepository.ListAsync(command.PartnerType, cancellationToken);

        foreach (var requirement in current.Where(requirement => !command.Documents.Contains(requirement.DocumentType)))
        {
            kycRequirementRepository.Remove(requirement);
        }

        foreach (var document in command.Documents.Distinct().Except(current.Select(requirement => requirement.DocumentType)))
        {
            kycRequirementRepository.Add(new KycRequirement(command.PartnerType, document));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
