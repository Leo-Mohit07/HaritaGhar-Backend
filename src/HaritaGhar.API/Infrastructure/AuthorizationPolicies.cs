namespace HaritaGhar.API.Infrastructure;

// Named policies instead of role strings scattered across controllers, so changing who counts as an
// admin (for example adding a support role later) is a one line change.
internal static class AuthorizationPolicies
{
    public const string Admin = nameof(Admin);
    public const string SuperAdmin = nameof(SuperAdmin);
    public const string Customer = nameof(Customer);
    public const string Partner = nameof(Partner);

    // Anyone who signed in by phone. Only for creating the profile that adds the other role.
    public const string CustomerOrPartner = nameof(CustomerOrPartner);
}
