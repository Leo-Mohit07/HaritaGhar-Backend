using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Abstractions.Storage;
using HaritaGhar.Application.Auditing;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Partners;

public sealed record ListPartnersQuery(PartnerStatus? Status, int Page = 1, int PageSize = 20) : IQuery<PagedResponse<PartnerSummaryResponse>>;

public sealed record GetPartnerQuery(Guid PartnerId) : IQuery<PartnerProfileResponse>, IAuditedQuery;

public sealed record GetPartnerDocumentFileQuery(Guid PartnerId, Guid DocumentId) : IQuery<PartnerDocumentFile>, IAuditedQuery;

public sealed record PartnerDocumentFile(byte[] Content, string ContentType, string FileName);

public sealed record ReviewPartnerDocumentCommand(Guid PartnerId, Guid DocumentId, bool Approve, string? RejectionReason) : ICommand;

public sealed record ActivatePartnerCommand(Guid PartnerId) : ICommand;

public sealed record SuspendPartnerCommand(Guid PartnerId, string Reason) : ICommand;

public sealed record ReinstatePartnerCommand(Guid PartnerId) : ICommand;

internal sealed class ListPartnersQueryValidator : AbstractValidator<ListPartnersQuery>
{
    public ListPartnersQueryValidator()
    {
        RuleFor(query => query.Status).IsInEnum().When(query => query.Status.HasValue);
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

internal sealed class ReviewPartnerDocumentCommandValidator : AbstractValidator<ReviewPartnerDocumentCommand>
{
    public ReviewPartnerDocumentCommandValidator()
    {
        RuleFor(command => command.PartnerId).NotEmpty();
        RuleFor(command => command.DocumentId).NotEmpty();

        // A rejection without a reason leaves the partner unable to fix the problem.
        RuleFor(command => command.RejectionReason).NotEmpty().MaximumLength(PartnerDocument.RejectionReasonMaxLength)
            .When(command => !command.Approve);
    }
}

internal sealed class SuspendPartnerCommandValidator : AbstractValidator<SuspendPartnerCommand>
{
    public SuspendPartnerCommandValidator()
    {
        RuleFor(command => command.PartnerId).NotEmpty();
        RuleFor(command => command.Reason).NotEmpty().MaximumLength(500);
    }
}

// Admin side of partner onboarding: reviewing KYC and deciding who may sell or serve on the platform.
internal sealed class PartnerAdministrationHandlers(
    IPartnerRepository partnerRepository,
    IKycRequirementRepository kycRequirementRepository,
    IKycFileStore kycFileStore,
    IPartnerQueries partnerQueries,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : IQueryHandler<ListPartnersQuery, PagedResponse<PartnerSummaryResponse>>,
      IQueryHandler<GetPartnerQuery, PartnerProfileResponse>,
      IQueryHandler<GetPartnerDocumentFileQuery, PartnerDocumentFile>,
      ICommandHandler<ReviewPartnerDocumentCommand>,
      ICommandHandler<ActivatePartnerCommand>,
      ICommandHandler<SuspendPartnerCommand>,
      ICommandHandler<ReinstatePartnerCommand>
{
    public async Task<Result<PagedResponse<PartnerSummaryResponse>>> Handle(ListPartnersQuery query, CancellationToken cancellationToken) =>
        await partnerQueries.ListAsync(query.Status, query.Page, query.PageSize, cancellationToken);

    public async Task<Result<PartnerProfileResponse>> Handle(GetPartnerQuery query, CancellationToken cancellationToken)
    {
        var partner = await partnerRepository.GetByIdAsync(query.PartnerId, cancellationToken);
        return partner is null ? PartnerErrors.NotFound : PartnerProfileResponse.From(partner, await kycRequirementRepository.GetPolicyAsync(cancellationToken));
    }

    public async Task<Result<PartnerDocumentFile>> Handle(GetPartnerDocumentFileQuery query, CancellationToken cancellationToken)
    {
        var partner = await partnerRepository.GetByIdAsync(query.PartnerId, cancellationToken);
        var document = partner?.Documents.FirstOrDefault(item => item.Id == query.DocumentId);
        if (document is null || await kycFileStore.ReadAsync(document.Id, cancellationToken) is not { } content)
        {
            return PartnerErrors.DocumentNotFound;
        }

        var extension = document.ContentType switch
        {
            "image/jpeg" => "jpg",
            "image/png" => "png",
            _ => "pdf"
        };
        return new PartnerDocumentFile(content, document.ContentType, $"{document.DocumentType}-{document.Id:N}.{extension}");
    }

    public async Task<Result> Handle(ReviewPartnerDocumentCommand command, CancellationToken cancellationToken)
    {
        var policy = await kycRequirementRepository.GetPolicyAsync(cancellationToken);
        return await ChangeAsync(command.PartnerId, partner => command.Approve
            ? partner.ApproveDocument(command.DocumentId, currentUser.UserId, Now)
            : partner.RejectDocument(command.DocumentId, command.RejectionReason!, currentUser.UserId, policy, Now), cancellationToken);
    }

    public async Task<Result> Handle(ActivatePartnerCommand command, CancellationToken cancellationToken)
    {
        var policy = await kycRequirementRepository.GetPolicyAsync(cancellationToken);
        return await ChangeAsync(command.PartnerId, partner => partner.Activate(currentUser.UserId, policy, Now), cancellationToken);
    }

    public Task<Result> Handle(SuspendPartnerCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.PartnerId, partner =>
        {
            partner.Suspend(command.Reason, Now);
            return Result.Success();
        }, cancellationToken);

    public async Task<Result> Handle(ReinstatePartnerCommand command, CancellationToken cancellationToken)
    {
        var policy = await kycRequirementRepository.GetPolicyAsync(cancellationToken);
        return await ChangeAsync(command.PartnerId, partner => partner.Reinstate(policy, Now), cancellationToken);
    }

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    private async Task<Result> ChangeAsync(Guid partnerId, Func<Partner, Result> change, CancellationToken cancellationToken)
    {
        var partner = await partnerRepository.GetByIdAsync(partnerId, cancellationToken);
        if (partner is null)
        {
            return PartnerErrors.NotFound;
        }

        var result = change(partner);
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
