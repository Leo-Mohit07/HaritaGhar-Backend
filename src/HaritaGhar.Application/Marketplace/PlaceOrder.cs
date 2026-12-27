using FluentValidation;
using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Application.Abstractions.Persistence;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Locations;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Taxes;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Marketplace;

public sealed record OrderItemInput(Guid PlantId, int Quantity);

public sealed record PlaceOrderCommand(Guid RequestId, Guid AddressId, IReadOnlyList<OrderItemInput> Items) : ICommand<OrderResponse>;

internal sealed class PlaceOrderCommandValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderCommandValidator()
    {
        RuleFor(command => command.RequestId).NotEmpty().WithMessage("Send a new unique id for each checkout, and the same one when retrying it.");
        RuleFor(command => command.AddressId).NotEmpty();
        RuleFor(command => command.Items).Cascade(CascadeMode.Stop).NotEmpty()
            .Must(items => items.Count <= Order.MaxItems).WithMessage($"An order can have at most {Order.MaxItems} different plants.")
            .Must(items => items.DistinctBy(item => item.PlantId).Count() == items.Count).WithMessage("List each plant once and use its quantity.");
        RuleForEach(command => command.Items).ChildRules(item =>
        {
            item.RuleFor(line => line.PlantId).NotEmpty();
            item.RuleFor(line => line.Quantity).InclusiveBetween(1, Order.MaxQuantityPerItem);
        });
    }
}

// Gathers what the order needs from the other modules; the rules themselves live in Order.Place.
// The order and the reduced stock are saved together. If two customers go for the same plant at the
// same moment, the row version check rejects the slower one with a 409, which the app can retry safely
// because the request id stays the same.
internal sealed class PlaceOrderCommandHandler(
    IOrderRepository orderRepository,
    IOrderQueries orderQueries,
    IPlantListingRepository plantRepository,
    ICustomerRepository customerRepository,
    IPartnerRepository partnerRepository,
    IUserRepository userRepository,
    ILocationRepository locationRepository,
    ITaxRuleRepository taxRuleRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : ICommandHandler<PlaceOrderCommand, OrderResponse>
{
    public async Task<Result<OrderResponse>> Handle(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        if (customer is null)
        {
            return CustomerErrors.NotFound;
        }

        var existing = await orderRepository.FindByRequestIdAsync(customer.Id, command.RequestId, cancellationToken);
        if (existing is not null)
        {
            return OrderResponse.ForCustomer(existing);
        }

        var address = customer.Addresses.FirstOrDefault(item => item.Id == command.AddressId);
        if (address is null)
        {
            return CustomerErrors.AddressNotFound;
        }

        var plants = (await plantRepository.GetManyAsync([.. command.Items.Select(item => item.PlantId)], cancellationToken))
            .ToDictionary(plant => plant.Id);
        if (plants.Count != command.Items.Count)
        {
            return PlantErrors.NotFound;
        }

        var seller = await partnerRepository.GetByIdAsync(plants[command.Items[0].PlantId].PartnerId, cancellationToken);
        if (seller is null)
        {
            return OrderErrors.SellerUnavailable;
        }

        // An admin can suspend the login without touching the partner profile. Asking the user directly, instead
        // of copying the status, means reactivating the login also brings the shop back.
        var sellerLogin = await userRepository.GetByIdAsync(seller.UserId, cancellationToken);
        if (sellerLogin?.Status != UserStatus.Active)
        {
            return OrderErrors.SellerUnavailable;
        }

        if (await orderQueries.HasUnpaidOrderAsync(customer.Id, seller.Id, cancellationToken))
        {
            return OrderErrors.UnpaidOrderExists;
        }

        var isInterState = await IsInterStateAsync(seller, address, cancellationToken);
        if (isInterState.IsFailure)
        {
            return isInterState.Error;
        }

        Dictionary<Guid, TaxRule> taxRules = [];
        foreach (var taxRuleId in plants.Values.Select(plant => plant.TaxRuleId).OfType<Guid>().Distinct())
        {
            if (await taxRuleRepository.GetAsync(taxRuleId, cancellationToken) is { } taxRule)
            {
                taxRules[taxRuleId] = taxRule;
            }
        }

        List<OrderLine> lines = [.. command.Items.Select(item =>
        {
            var plant = plants[item.PlantId];
            var taxRule = plant.TaxRuleId is { } taxRuleId ? taxRules.GetValueOrDefault(taxRuleId) : null;
            return new OrderLine(plant, taxRule, item.Quantity);
        })];

        var order = Order.Place(
            command.RequestId, customer, seller, address, isInterState.Value, lines, timeProvider.GetUtcNow().UtcDateTime);
        if (order.IsFailure)
        {
            return order.Error;
        }

        orderRepository.Add(order.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return OrderResponse.ForCustomer(order.Value);
    }

    // GST is CGST plus SGST inside one state and IGST across states. Guessing when a city is missing
    // would put the wrong tax on the invoice, so we ask for the city instead.
    private async Task<Result<bool>> IsInterStateAsync(Partner seller, CustomerAddress address, CancellationToken cancellationToken)
    {
        var sellerCity = seller.CityId is { } sellerCityId ? await locationRepository.GetCityAsync(sellerCityId, cancellationToken) : null;
        if (sellerCity is null || !await IsServedAsync(sellerCity, cancellationToken))
        {
            return OrderErrors.SellerUnavailable;
        }

        var customerCity = address.CityId is { } customerCityId ? await locationRepository.GetCityAsync(customerCityId, cancellationToken) : null;
        if (customerCity is null)
        {
            return OrderErrors.AddressCityRequired;
        }

        if (!await IsServedAsync(customerCity, cancellationToken))
        {
            return OrderErrors.CityNotServed;
        }

        // The city picks the GST split, so it has to agree with where the parcel really goes. The PIN code
        // settles the state exactly, also near a border. The distance check still catches a wrong city
        // within the state, and is all we have for a PIN code that is missing from our list.
        var postalCodeStates = await locationRepository.ListStatesForPostalCodeAsync(address.PostalCode, cancellationToken);
        if (!customerCity.CouldContain(address.Location)
            || (postalCodeStates.Count > 0 && !postalCodeStates.Contains(customerCity.StateId)))
        {
            return OrderErrors.AddressCityMismatch;
        }

        return sellerCity.StateId != customerCity.StateId;
    }

    // Switching off a state switches off its cities too, without having to change each one.
    private async Task<bool> IsServedAsync(City city, CancellationToken cancellationToken) =>
        city.IsActive && await locationRepository.GetStateAsync(city.StateId, cancellationToken) is { IsActive: true };
}
