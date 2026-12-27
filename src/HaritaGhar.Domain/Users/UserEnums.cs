namespace HaritaGhar.Domain.Users;

// One phone number is one account, and it can be Customer and Partner at once: a farmer who sells saplings
// also buys them. Staff accounts hold exactly one role. Partner covers every supply-side actor (nurseries,
// gardeners, equipment owners, farm workers); which kind someone is lives on the Partner profile.
public enum UserRole
{
    Customer = 1,
    Partner = 2,
    Admin = 3,
    SuperAdmin = 4
}

public enum UserStatus
{
    PendingVerification = 1,
    Active = 2,
    Suspended = 3,
    Deleted = 4
}

public enum OtpPurpose
{
    Registration = 1,
    Login = 2
}

// WhatsApp is the default because most of our users already have it and it is cheaper than SMS in
// India; SMS stays available as a fallback once a provider is configured.
public enum OtpChannel
{
    WhatsApp = 1,
    Sms = 2
}

public enum DevicePlatform
{
    Android = 1,
    iOS = 2,
    Web = 3
}
