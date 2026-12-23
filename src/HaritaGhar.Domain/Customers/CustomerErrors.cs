using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Customers;

public static class CustomerErrors
{
    public static readonly Error NotFound = Error.NotFound("Customer.NotFound", "Customer profile not found.");

    public static readonly Error AlreadyExists = Error.Conflict("Customer.AlreadyExists", "A customer profile already exists for this account.");

    public static readonly Error Suspended = Error.Forbidden("Customer.Suspended", "This customer profile is suspended.");

    public static readonly Error AddressNotFound = Error.NotFound("Customer.AddressNotFound", "Address not found.");

    public static readonly Error MaxAddressesReached =
        Error.Conflict("Customer.MaxAddressesReached", $"You can save at most {Customer.MaxAddresses} addresses.");
}
