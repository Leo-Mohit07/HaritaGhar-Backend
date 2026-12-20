using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;

namespace HaritaGhar.Application.Customers;

public sealed record UpdateCustomerProfileCommand(string FullName, string? Email, string? ProfilePhotoUrl, PreferredLanguage PreferredLanguage)
    : ICommand<CustomerProfileResponse>;

internal sealed class UpdateCustomerProfileCommandValidator : AbstractValidator<UpdateCustomerProfileCommand>
{
    public UpdateCustomerProfileCommandValidator()
    {
        RuleFor(command => command.FullName).NotEmpty().MaximumLength(Customer.NameMaxLength);
        RuleFor(command => command.Email).Must(email => Email.Create(email).IsSuccess)
            .When(command => !string.IsNullOrWhiteSpace(command.Email)).WithMessage("Email address is not valid.");
        RuleFor(command => command.ProfilePhotoUrl).MaximumLength(1000)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            .When(command => !string.IsNullOrWhiteSpace(command.ProfilePhotoUrl)).WithMessage("Profile photo must be an https URL.");
        RuleFor(command => command.PreferredLanguage).IsInEnum();
    }
}

internal sealed class UpdateCustomerProfileCommandHandler(
    ICustomerRepository customerRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<UpdateCustomerProfileCommand, CustomerProfileResponse>
{
    public async Task<Result<CustomerProfileResponse>> Handle(UpdateCustomerProfileCommand command, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var email = string.IsNullOrWhiteSpace(command.Email) ? null : Email.Create(command.Email).Value;
        var result = customer.UpdateProfile(
            command.FullName, email, command.ProfilePhotoUrl, command.PreferredLanguage, timeProvider.GetUtcNow().UtcDateTime);

        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerProfileResponse.From(customer);
    }
}
