namespace HaritaGhar.Domain.Customers;

public enum CustomerStatus
{
    Active = 1,
    Suspended = 2
}

// Hindi and Marathi are first because the early target users are home gardeners and small farmers
// in Maharashtra; the list can grow without a migration since it is stored as text.
public enum PreferredLanguage
{
    English = 1,
    Hindi = 2,
    Marathi = 3
}

public enum AddressType
{
    Home = 1,
    Work = 2,
    Farm = 3,
    Other = 4
}
