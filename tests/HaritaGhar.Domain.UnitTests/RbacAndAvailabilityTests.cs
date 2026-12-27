using HaritaGhar.Domain.Authorization;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Partners;

namespace HaritaGhar.Domain.UnitTests;

public sealed class RbacAndAvailabilityTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Permission_can_be_granted_and_revoked()
    {
        var role = Role.Create("Support", "Answers questions", Now);

        role.Grant(Permissions.TaxManage, Now).IsSuccess.ShouldBeTrue();
        role.Grant(Permissions.TaxManage, Now).Error.ShouldBe(RoleErrors.AlreadyGranted);
        role.Revoke(Permissions.TaxManage).IsSuccess.ShouldBeTrue();
        role.Has(Permissions.TaxManage).ShouldBeFalse();
    }

    [Fact]
    public void Built_in_roles_keep_their_name_and_cannot_be_deleted()
    {
        var role = Role.Create("Admin", "Everything", Now, isBuiltIn: true);

        role.Describe("Boss", "Everything").Error.ShouldBe(RoleErrors.BuiltIn);
        role.EnsureCanBeDeleted().Error.ShouldBe(RoleErrors.BuiltIn);
        role.Describe("Admin", "New wording").IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void No_built_in_role_starts_with_an_owner_decision_or_an_unknown_permission()
    {
        string[] ownerOnly = [Permissions.RolesManage, Permissions.StaffManage, Permissions.AuditRead, Permissions.KycManage, Permissions.CommissionManage];
        var granted = Permissions.BuiltInRoles.SelectMany(role => role.Permissions).ToArray();

        granted.ShouldAllBe(code => !ownerOnly.Contains(code) && Permissions.All.Any(permission => permission.Code == code));
    }

    [Fact]
    public void Working_hours_must_end_after_they_start() =>
        WorkingHours.Create(DayOfWeek.Monday, new TimeOnly(18, 0), new TimeOnly(9, 0)).IsFailure.ShouldBeTrue();

    [Fact]
    public void Overlapping_blocks_on_the_same_day_are_rejected()
    {
        var partner = NewPartner();
        WorkingHours[] hours =
        [
            WorkingHours.Create(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(13, 0)).Value,
            WorkingHours.Create(DayOfWeek.Monday, new TimeOnly(12, 0), new TimeOnly(17, 0)).Value
        ];

        partner.SetWorkingHours(hours, Now).Error.ShouldBe(PartnerErrors.OverlappingWorkingHours);
    }

    [Fact]
    public void Same_times_on_different_days_are_fine()
    {
        var partner = NewPartner();
        WorkingHours[] hours =
        [
            WorkingHours.Create(DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(13, 0)).Value,
            WorkingHours.Create(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(13, 0)).Value
        ];

        partner.SetWorkingHours(hours, Now).IsSuccess.ShouldBeTrue();
        partner.WorkingHours[0].Day.ShouldBe(DayOfWeek.Monday);
    }

    [Fact]
    public void Partner_must_be_active_to_accept_work() =>
        NewPartner().SetAcceptingWork(true, Now).Error.ShouldBe(PartnerErrors.NotActiveForWork);

    private static Partner NewPartner() =>
        Partner.Register(Guid.NewGuid(), PhoneNumber.Create("+918888877777").Value, "Ravi More", PartnerCapabilities.Gardener, Now).Value;
}
