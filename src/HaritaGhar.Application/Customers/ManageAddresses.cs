using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;

namespace HaritaGhar.Application.Customers;

public sealed record AddCustomerAddressCommand(AddressInput Address, bool MakeDefault) : ICommand<CustomerAddressResponse>;

public sealed record UpdateCustomerAddressCommand(Guid AddressId, AddressInput Address) : ICommand<CustomerAddressResponse>;

public sealed record RemoveCustomerAddressCommand(Guid AddressId) : ICommand;

public sealed record SetDefaultCustomerAddressCommand(Guid AddressId) : ICommand;

internal sealed class AddCustomerAddressCommandValidator : AbstractValidator<AddCustomerAddressCommand>
{
    public AddCustomerAddressCommandValidator() =>
        RuleFor(command => command.Address).NotNull().SetValidator(new AddressInputValidator());
}

internal sealed class UpdateCustomerAddressCommandValidator : AbstractValidator<UpdateCustomerAddressCommand>
{
    public UpdateCustomerAddressCommandValidator()
    {
        RuleFor(command => command.AddressId).NotEmpty();
        RuleFor(command => command.Address).NotNull().SetValidator(new AddressInputValidator());
    }
}

// All address operations share the same "load my customer, change it, save" shape, so they live in
// one handler class to avoid four nearly identical files.
internal sealed class CustomerAddressCommandHandlers(
    ICustomerRepository customerRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<AddCustomerAddressCommand, CustomerAddressResponse>,
      ICommandHandler<UpdateCustomerAddressCommand, CustomerAddressResponse>,
      ICommandHandler<RemoveCustomerAddressCommand>,
      ICommandHandler<SetDefaultCustomerAddressCommand>
{
    public async Task<Result<CustomerAddressResponse>> Handle(AddCustomerAddressCommand command, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var result = customer.AddAddress(command.Address.ToDetails(), command.MakeDefault, Now);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerAddressResponse.From(result.Value);
    }

    public async Task<Result<CustomerAddressResponse>> Handle(UpdateCustomerAddressCommand command, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var result = customer.UpdateAddress(command.AddressId, command.Address.ToDetails(), Now);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerAddressResponse.From(customer.Addresses.First(address => address.Id == command.AddressId));
    }

    public Task<Result> Handle(RemoveCustomerAddressCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(customer => customer.RemoveAddress(command.AddressId, Now), cancellationToken);

    public Task<Result> Handle(SetDefaultCustomerAddressCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(customer => customer.SetDefaultAddress(command.AddressId, Now), cancellationToken);

    private DateTime Now => timeProvider.GetUtcNow().UtcDateTime;

    private async Task<Result> ChangeAsync(Func<Customer, Result> change, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var result = change(customer);
        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
