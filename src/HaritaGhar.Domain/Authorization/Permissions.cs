namespace HaritaGhar.Domain.Authorization;

// Every permission the code checks for. They live in code rather than only in the database because an
// endpoint that checks a permission nobody can ever be granted is a bug we want to catch at compile
// time; the seeder makes sure each one also exists as a row that can be granted or revoked.
public static class Permissions
{
    public const string UsersRead = "users.read";
    public const string UsersSuspend = "users.suspend";
    public const string PartnersRead = "partners.read";
    public const string PartnersKyc = "partners.kyc";
    public const string PartnersReview = "partners.review";
    public const string LocationsManage = "locations.manage";
    public const string TaxManage = "tax.manage";
    public const string PaymentsManage = "payments.manage";
    public const string MasterDataManage = "masterdata.manage";
    public const string KycManage = "kyc.manage";
    public const string CommissionManage = "commission.manage";
    public const string RolesManage = "roles.manage";
    public const string StaffManage = "staff.manage";
    public const string AuditRead = "audit.read";

    public static readonly IReadOnlyList<(string Code, string Description)> All =
    [
        (UsersRead, "Find and view customer and partner accounts."),
        (UsersSuspend, "Suspend or reactivate customer and partner accounts."),
        (PartnersRead, "View partner profiles and which documents they sent."),
        (PartnersKyc, "Open the KYC files themselves, such as Aadhaar and PAN copies."),
        (PartnersReview, "Approve or reject KYC documents and activate, suspend or reinstate partners."),
        (LocationsManage, "Add states, districts and cities and switch them on or off."),
        (TaxManage, "Create and change GST tax rules."),
        (PaymentsManage, "View refunds and retry the ones that failed."),
        (MasterDataManage, "Edit plant categories, units, equipment types, skills, crops, reasons and other lists."),
        (KycManage, "Decide which documents each type of partner must provide."),
        (CommissionManage, "See and set HaritaGhar's commission rates."),
        (RolesManage, "Create staff roles and choose their permissions."),
        (StaffManage, "Add staff, change their role, reset their sign-in and suspend them."),
        (AuditRead, "See what every staff member did.")
    ];

    // Who may do what, what it takes to become a partner, what HaritaGhar earns and who is watched are the
    // owner's decisions. A SuperAdmin can still hand any of them to a role.
    private static readonly string[] OwnerOnly = [KycManage, CommissionManage, RolesManage, StaffManage, AuditRead];

    // Starting points, so the owner can add a support person on day one without designing roles first.
    public static readonly IReadOnlyList<(string Name, string Description, IReadOnlyList<string> Permissions)> BuiltInRoles =
    [
        ("Admin", "Everything except the owner's own decisions.", [.. All.Select(permission => permission.Code).Except(OwnerOnly)]),
        ("Support", "Looks up customers and partners to answer their questions.", [UsersRead, PartnersRead]),
        ("KYC reviewer", "Checks documents and decides who may sell or work.", [PartnersRead, PartnersKyc, PartnersReview]),
        ("Finance", "Handles refunds and GST rules.", [PaymentsManage, TaxManage]),
        ("Catalogue", "Keeps the lists and locations up to date.", [MasterDataManage, LocationsManage]),
        ("Operations", "Runs the day to day and stops abuse.", [UsersRead, UsersSuspend, PartnersRead, LocationsManage])
    ];
}
