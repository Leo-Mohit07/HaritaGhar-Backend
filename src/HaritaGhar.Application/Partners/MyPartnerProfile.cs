using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Application.Abstractions.Storage;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Locations;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Application.Partners;

public sealed record GetMyPartnerProfileQuery : IQuery<PartnerProfileResponse>;

public sealed record UpdatePartnerProfileCommand(
    string FullName,
    string? BusinessName,
    string? Description,
    string? Email,
    string? ProfilePhotoUrl,
    PartnerCapabilities Capabilities,
    decimal? BaseLatitude,
    decimal? BaseLongitude,
    decimal? ServiceRadiusKm,
    Guid? CityId) : ICommand<PartnerProfileResponse>;

public sealed record SubmitPartnerDocumentCommand(DocumentType DocumentType, byte[] Content) : ICommand<PartnerDocumentResponse>;

internal sealed class UpdatePartnerProfileCommandValidator : AbstractValidator<UpdatePartnerProfileCommand>
{
    public UpdatePartnerProfileCommandValidator()
    {
        RuleFor(command => command.FullName).NotEmpty().MaximumLength(Partner.NameMaxLength);
        RuleFor(command => command.BusinessName).MaximumLength(Partner.BusinessNameMaxLength);
        RuleFor(command => command.Description).MaximumLength(Partner.DescriptionMaxLength);
        RuleFor(command => command.Email).Must(email => Email.Create(email).IsSuccess)
            .When(command => !string.IsNullOrWhiteSpace(command.Email)).WithMessage("Email address is not valid.");
        RuleFor(command => command.ProfilePhotoUrl).HttpsUrl();
        RuleFor(command => command.Capabilities).ValidCapabilities();

        // Latitude and longitude only make sense as a pair; half a coordinate would silently drop the location.
        RuleFor(command => command)
            .Must(command => command.BaseLatitude.HasValue == command.BaseLongitude.HasValue)
            .WithName("BaseLocation").WithMessage("Provide both latitude and longitude, or neither.");
        RuleFor(command => command.BaseLatitude).InclusiveBetween(-90m, 90m);
        RuleFor(command => command.BaseLongitude).InclusiveBetween(-180m, 180m);
        RuleFor(command => command.ServiceRadiusKm).InclusiveBetween(0.5m, 500m);
    }
}

internal sealed class SubmitPartnerDocumentCommandValidator : AbstractValidator<SubmitPartnerDocumentCommand>
{
    public SubmitPartnerDocumentCommandValidator()
    {
        RuleFor(command => command.DocumentType).IsInEnum();
        RuleFor(command => command.Content).NotEmpty().Must(content => content.Length <= PartnerDocument.MaxFileBytes)
            .WithName("File").WithMessage(PartnerErrors.UnsupportedFile.Description);
    }
}

internal sealed class MyPartnerProfileHandlers(
    IPartnerRepository partnerRepository,
    IKycRequirementRepository kycRequirementRepository,
    ILocationRepository locationRepository,
    IKycFileStore kycFileStore,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : IQueryHandler<GetMyPartnerProfileQuery, PartnerProfileResponse>,
      ICommandHandler<UpdatePartnerProfileCommand, PartnerProfileResponse>,
      ICommandHandler<SubmitPartnerDocumentCommand, PartnerDocumentResponse>
{
    public async Task<Result<PartnerProfileResponse>> Handle(GetMyPartnerProfileQuery query, CancellationToken cancellationToken)
    {
        var partner = await partnerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        return partner is null ? PartnerErrors.NotFound : PartnerProfileResponse.From(partner, await kycRequirementRepository.GetPolicyAsync(cancellationToken));
    }

    public async Task<Result<PartnerProfileResponse>> Handle(UpdatePartnerProfileCommand command, CancellationToken cancellationToken)
    {
        var partner = await partnerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (partner is null)
        {
            return PartnerErrors.NotFound;
        }

        var email = string.IsNullOrWhiteSpace(command.Email) ? null : Email.Create(command.Email).Value;
        var location = command.BaseLatitude is { } latitude && command.BaseLongitude is { } longitude
            ? GeoCoordinate.Create(latitude, longitude).Value
            : null;

        // The seller's city decides how GST is split, so it has to exist and fit the place on the map.
        if (command.CityId is { } cityId)
        {
            var city = await locationRepository.GetCityAsync(cityId, cancellationToken);
            if (city is null)
            {
                return LocationErrors.CityNotFound;
            }

            if (location is not null && !city.CouldContain(location))
            {
                return PartnerErrors.CityMismatch;
            }
        }

        var result = partner.UpdateProfile(
            command.FullName,
            command.BusinessName,
            command.Description,
            email,
            command.ProfilePhotoUrl,
            command.Capabilities,
            location,
            command.ServiceRadiusKm,
            command.CityId,
            timeProvider.GetUtcNow().UtcDateTime);

        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PartnerProfileResponse.From(partner, await kycRequirementRepository.GetPolicyAsync(cancellationToken));
    }

    public async Task<Result<PartnerDocumentResponse>> Handle(SubmitPartnerDocumentCommand command, CancellationToken cancellationToken)
    {
        var partner = await partnerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (partner is null)
        {
            return PartnerErrors.NotFound;
        }

        if (PartnerDocument.DetectContentType(command.Content) is not { } contentType)
        {
            return PartnerErrors.UnsupportedFile;
        }

        var result = partner.SubmitDocument(command.DocumentType, contentType, command.Content.Length, timeProvider.GetUtcNow().UtcDateTime);
        if (result.IsFailure)
        {
            return result.Error;
        }

        kycFileStore.Add(result.Value.Id, command.Content);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PartnerDocumentResponse.From(result.Value);
    }
}
