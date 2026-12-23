using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;

namespace HaritaGhar.Domain.UnitTests;

public sealed class CustomerAddressTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    private static Customer NewCustomer() => Customer.Create(Guid.NewGuid(), PhoneNumber.Create("+919876543210").Value, "Asha Patil", Now);

    private static AddressDetails Address(string label) =>
        new(label, AddressType.Home, "12 Garden Lane", null, null, "Pune", null, "411001", GeoCoordinate.Create(18.52m, 73.85m).Value);

    [Fact]
    public void First_address_becomes_default_automatically()
    {
        var customer = NewCustomer();

        customer.AddAddress(Address("Home"), makeDefault: false, Now).Value.IsDefault.ShouldBeTrue();
    }

    [Fact]
    public void Only_one_address_is_default_at_a_time()
    {
        var customer = NewCustomer();
        customer.AddAddress(Address("Home"), makeDefault: false, Now);
        var farm = customer.AddAddress(Address("Farm"), makeDefault: true, Now.AddMinutes(1)).Value;

        customer.Addresses.Count(address => address.IsDefault).ShouldBe(1);
        farm.IsDefault.ShouldBeTrue();
    }

    [Fact]
    public void Removing_the_default_promotes_the_newest_remaining_address()
    {
        var customer = NewCustomer();
        var home = customer.AddAddress(Address("Home"), makeDefault: true, Now).Value;
        var work = customer.AddAddress(Address("Work"), makeDefault: false, Now.AddMinutes(1)).Value;
        customer.AddAddress(Address("Shop"), makeDefault: false, Now.AddMinutes(2));

        customer.RemoveAddress(home.Id, Now.AddMinutes(3));

        customer.Addresses.Single(address => address.IsDefault).Label.ShouldBe("Shop");
        work.IsDefault.ShouldBeFalse();
    }

    [Fact]
    public void Address_limit_is_enforced()
    {
        var customer = NewCustomer();
        for (var i = 0; i < Customer.MaxAddresses; i++)
        {
            customer.AddAddress(Address($"Place {i}"), makeDefault: false, Now);
        }

        customer.AddAddress(Address("One too many"), makeDefault: false, Now).Error.ShouldBe(CustomerErrors.MaxAddressesReached);
    }
}
