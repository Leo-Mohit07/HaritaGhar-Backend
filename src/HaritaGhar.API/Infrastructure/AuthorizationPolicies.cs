namespace HaritaGhar.API.Infrastructure;

// Named policies instead of role strings scattered across controllers, so changing who counts as an
// admin (for example adding a support role later) is a one line change.
internal static class AuthorizationPolicies
{
    public const string Admin = nameof(Admin);
    public const string SuperAdmin = nameof(SuperAdmin);
    public const string Customer = nameof(Customer);
    public const string Partner = nameof(Partner);
}

internal static class RateLimitPolicies
{
    // OTP endpoints cost money per call and are the first target of abuse, so they get a strict
    // per-IP limit on top of the per-phone-number limit enforced in the handler.
    public const string Otp = "otp";
}
