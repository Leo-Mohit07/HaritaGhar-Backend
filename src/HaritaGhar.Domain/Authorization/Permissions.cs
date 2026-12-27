namespace HaritaGhar.Domain.Authorization;

// Every permission the code checks for. They live in code rather than only in the database because an
// endpoint that checks a permission nobody can ever be granted is a bug we want to catch at compile
// time; the seeder makes sure each one also exists as a row admins can grant or revoke.
public static class Permissions
{
    public const string UsersRead = "users.read";
    public const string UsersSuspend = "users.suspend";
    public const string PartnersRead = "partners.read";
    public const string PartnersReview = "partners.review";
    public const string LocationsManage = "locations.manage";
    public const string TaxManage = "tax.manage";
    public const string PaymentsManage = "payments.manage";
    public const string MasterDataManage = "masterdata.manage";
    public const string KycManage = "kyc.manage";
    public const string CommissionManage = "commission.manage";
    public const string RolesManage = "roles.manage";

    public static readonly IReadOnlyList<(string Code, string Description)> All =
    [
        (UsersRead, "View customer, partner and admin accounts."),
        (UsersSuspend, "Suspend or reactivate any account."),
        (PartnersRead, "View partner profiles and KYC documents."),
        (PartnersReview, "Approve or reject KYC documents and activate, suspend or reinstate partners."),
        (LocationsManage, "Add states, districts and cities and switch them on or off."),
        (TaxManage, "Create and change GST tax rules."),
        (PaymentsManage, "View refunds and retry the ones that failed."),
        (MasterDataManage, "Edit plant categories, units, equipment types, skills, crops, reasons and other lists."),
        (KycManage, "Decide which documents each type of partner must provide."),
        (CommissionManage, "See and set HaritaGhar's commission rates."),
        (RolesManage, "Grant and revoke permissions for admin roles.")
    ];

    // Who may do what, what it takes to become a partner and what HaritaGhar earns are the owner's
    // decisions. A SuperAdmin can still hand any of them to ordinary admins.
    private static readonly string[] OwnerOnly = [KycManage, CommissionManage, RolesManage];

    public static IEnumerable<string> DefaultFor(Users.UserRole role) => role switch
    {
        Users.UserRole.SuperAdmin => All.Select(permission => permission.Code),
        Users.UserRole.Admin => All.Select(permission => permission.Code).Except(OwnerOnly),
        _ => []
    };
}
