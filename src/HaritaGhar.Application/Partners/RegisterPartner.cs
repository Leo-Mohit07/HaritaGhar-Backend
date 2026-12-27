using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Partners;

public sealed record RegisterPartnerCommand(string FullName, PartnerCapabilities Capabilities) : ICommand<PartnerProfileResponse>;

internal sealed class RegisterPartnerCommandValidator : AbstractValidator<RegisterPartnerCommand>
{
    public RegisterPartnerCommandValidator()
    {
        RuleFor(command => command.FullName).NotEmpty().MaximumLength(Partner.NameMaxLength);
        RuleFor(command => command.Capabilities).ValidCapabilities();
    }
}

internal sealed class RegisterPartnerCommandHandler(
    IPartnerRepository partnerRepository,
    IKycRequirementRepository kycRequirementRepository,
    IUserRepository userRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<RegisterPartnerCommand, PartnerProfileResponse>
{
    public async Task<Result<PartnerProfileResponse>> Handle(RegisterPartnerCommand command, CancellationToken cancellationToken)
    {
        if (await partnerRepository.ExistsForUserAsync(currentUser.UserId, cancellationToken))
        {
            return PartnerErrors.AlreadyExists;
        }

        var user = await userRepository.GetByIdAsync(currentUser.UserId, cancellationToken);
        if (user?.PhoneNumber is null)
        {
            return UserErrors.NotFound;
        }

        // A customer who wants to sell gets the partner side with this profile, saved in the same transaction.
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var allowed = user.BecomePartner(currentUser.SessionId, nowUtc);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var registration = Partner.Register(user.Id, user.PhoneNumber, command.FullName, command.Capabilities, nowUtc);
        if (registration.IsFailure)
        {
            return registration.Error;
        }

        partnerRepository.Add(registration.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return PartnerProfileResponse.From(registration.Value, await kycRequirementRepository.GetPolicyAsync(cancellationToken));
    }
}
