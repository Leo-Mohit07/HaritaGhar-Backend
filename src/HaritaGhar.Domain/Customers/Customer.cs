using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Customers;

// Buyer-side profile: the person ordering plants, booking a maintenance contract or renting tools.
// It is created explicitly after the first sign in rather than automatically, because onboarding
// asks for a name and we would rather not store half-empty profiles.
public sealed class Customer : AggregateRoot
{
    public const int MaxAddresses = 10;
    public const int NameMaxLength = 100;

    private readonly List<CustomerAddress> _addresses = [];

    private Customer(Guid id, Guid userId, PhoneNumber phoneNumber, string fullName, DateTime nowUtc)
        : base(id)
    {
        UserId = userId;
        PhoneNumber = phoneNumber;
        FullName = fullName;
        PreferredLanguage = PreferredLanguage.English;
        Status = CustomerStatus.Active;
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    private Customer()
    {
    }

    public Guid UserId { get; private set; }

    // Copied from the login at creation so order and delivery flows can contact the customer without
    // a cross-module lookup.
    public PhoneNumber PhoneNumber { get; private set; } = null!;

    public string FullName { get; private set; } = string.Empty;

    public Email? Email { get; private set; }

    public string? ProfilePhotoUrl { get; private set; }

    public PreferredLanguage PreferredLanguage { get; private set; }

    public CustomerStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<CustomerAddress> Addresses => _addresses.AsReadOnly();

    public static Customer Create(Guid userId, PhoneNumber phoneNumber, string fullName, DateTime nowUtc)
    {
        var customer = new Customer(Guid.CreateVersion7(), userId, phoneNumber, fullName.Trim(), nowUtc);
        customer.RaiseDomainEvent(new CustomerProfileCreatedDomainEvent(customer.Id, userId));
        return customer;
    }

    public Result UpdateProfile(string fullName, Email? email, string? profilePhotoUrl, PreferredLanguage language, DateTime nowUtc)
    {
        if (Status == CustomerStatus.Suspended)
        {
            return CustomerErrors.Suspended;
        }

        FullName = fullName.Trim();
        Email = email;
        ProfilePhotoUrl = profilePhotoUrl;
        PreferredLanguage = language;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    // The first address always becomes the default so checkout never has to ask "where to?" when the
    // customer has only one place on file.
    public Result<CustomerAddress> AddAddress(AddressDetails details, bool makeDefault, DateTime nowUtc)
    {
        if (Status == CustomerStatus.Suspended)
        {
            return CustomerErrors.Suspended;
        }

        if (_addresses.Count >= MaxAddresses)
        {
            return CustomerErrors.MaxAddressesReached;
        }

        var shouldBeDefault = makeDefault || _addresses.Count == 0;
        if (shouldBeDefault)
        {
            UnsetCurrentDefault();
        }

        var address = new CustomerAddress(Id, details, shouldBeDefault, nowUtc);
        _addresses.Add(address);
        UpdatedAtUtc = nowUtc;

        RaiseDomainEvent(new CustomerAddressAddedDomainEvent(Id, address.Id));
        if (shouldBeDefault)
        {
            RaiseDomainEvent(new CustomerDefaultAddressChangedDomainEvent(Id, address.Id));
        }

        return address;
    }

    public Result UpdateAddress(Guid addressId, AddressDetails details, DateTime nowUtc)
    {
        var address = _addresses.FirstOrDefault(a => a.Id == addressId);
        if (address is null)
        {
            return CustomerErrors.AddressNotFound;
        }

        address.Apply(details);
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    // Removing the default promotes the most recently added remaining address, so the customer is never
    // left with saved addresses but no default.
    public Result RemoveAddress(Guid addressId, DateTime nowUtc)
    {
        var address = _addresses.FirstOrDefault(a => a.Id == addressId);
        if (address is null)
        {
            return CustomerErrors.AddressNotFound;
        }

        _addresses.Remove(address);

        if (address.IsDefault && _addresses.Count > 0)
        {
            var promoted = _addresses.OrderByDescending(a => a.CreatedAtUtc).First();
            promoted.MarkAsDefault();
            RaiseDomainEvent(new CustomerDefaultAddressChangedDomainEvent(Id, promoted.Id));
        }

        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }

    public Result SetDefaultAddress(Guid addressId, DateTime nowUtc)
    {
        var address = _addresses.FirstOrDefault(a => a.Id == addressId);
        if (address is null)
        {
            return CustomerErrors.AddressNotFound;
        }

        if (address.IsDefault)
        {
            return Result.Success();
        }

        UnsetCurrentDefault();
        address.MarkAsDefault();
        UpdatedAtUtc = nowUtc;
        RaiseDomainEvent(new CustomerDefaultAddressChangedDomainEvent(Id, addressId));
        return Result.Success();
    }

    private void UnsetCurrentDefault() => _addresses.FirstOrDefault(a => a.IsDefault)?.UnmarkAsDefault();
}
