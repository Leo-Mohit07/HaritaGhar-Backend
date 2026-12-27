using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Customers;

public sealed record CreateCustomerProfileCommand(string FullName) : ICommand<CustomerProfileResponse>;

internal sealed class CreateCustomerProfileCommandValidator : AbstractValidator<CreateCustomerProfileCommand>
{
    public CreateCustomerProfileCommandValidator() =>
        RuleFor(command => command.FullName).NotEmpty().MaximumLength(Customer.NameMaxLength);
}

internal sealed class CreateCustomerProfileCommandHandler(
    ICustomerRepository customerRepository,
    IUserRepository userRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<CreateCustomerProfileCommand, CustomerProfileResponse>
{
    public async Task<Result<CustomerProfileResponse>> Handle(CreateCustomerProfileCommand command, CancellationToken cancellationToken)
    {
        if (await customerRepository.ExistsForUserAsync(currentUser.UserId, cancellationToken))
        {
            return CustomerErrors.AlreadyExists;
        }

        // The phone number comes from the verified login, not from the request, so the profile always
        // carries a number that has actually received an OTP.
        var user = await userRepository.GetByIdAsync(currentUser.UserId, cancellationToken);
        if (user?.PhoneNumber is null)
        {
            return UserErrors.NotFound;
        }

        // A partner who wants to buy gets the customer side with this profile, saved in the same transaction.
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var allowed = user.BecomeCustomer(nowUtc);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var customer = Customer.Create(user.Id, user.PhoneNumber, command.FullName, nowUtc);
        customerRepository.Add(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return CustomerProfileResponse.From(customer);
    }
}
