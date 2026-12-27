using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Domain.UnitTests;

public sealed class UserSessionTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    private static User NewUser(UserRole role = UserRole.Customer) =>
        User.RegisterWithVerifiedPhone(PhoneNumber.Create("+919876543210").Value, role, Now).Value;

    private static RefreshToken SignIn(User user, string hash, string device) =>
        user.StartSession(hash, Lifetime, device, DevicePlatform.Android, null, null, "127.0.0.1", Now);

    [Fact]
    public void Phone_sign_up_cannot_create_admins() =>
        User.RegisterWithVerifiedPhone(PhoneNumber.Create("+919876543210").Value, UserRole.Admin, Now).Error
            .ShouldBe(UserErrors.RoleNotAllowedForPhoneSignUp);

    [Fact]
    public void Rotation_revokes_the_old_token_and_links_it_to_the_new_one()
    {
        var user = NewUser();
        var original = SignIn(user, "hash-1", "device-a");

        var rotated = user.RotateRefreshToken("hash-1", "hash-2", Lifetime, "device-a", "127.0.0.1", Now.AddMinutes(20));

        rotated.IsSuccess.ShouldBeTrue();
        original.IsRevoked.ShouldBeTrue();
        original.ReplacedByTokenId.ShouldBe(rotated.Value.Id);
    }

    [Fact]
    public void Replaying_a_rotated_token_signs_out_every_session()
    {
        var user = NewUser();
        SignIn(user, "hash-1", "device-a");
        SignIn(user, "hash-other", "device-b");
        user.RotateRefreshToken("hash-1", "hash-2", Lifetime, "device-a", "127.0.0.1", Now);

        var replay = user.RotateRefreshToken("hash-1", "hash-3", Lifetime, "device-a", "10.0.0.9", Now);

        replay.Error.ShouldBe(UserErrors.SuspiciousActivity);
        user.RefreshTokens.ShouldAllBe(token => token.IsRevoked);
        user.DomainEvents.OfType<SuspiciousTokenReuseDetectedDomainEvent>().ShouldHaveSingleItem();
    }

    [Fact]
    public void Expired_refresh_token_is_rejected()
    {
        var user = NewUser();
        SignIn(user, "hash-1", "device-a");

        user.RotateRefreshToken("hash-1", "hash-2", Lifetime, "device-a", "127.0.0.1", Now.Add(Lifetime))
            .Error.ShouldBe(UserErrors.RefreshTokenExpired);
    }

    [Fact]
    public void Partner_signing_in_on_a_new_device_ends_the_old_device_session()
    {
        var partner = NewUser(UserRole.Partner);
        var oldPhone = SignIn(partner, "hash-1", "old-phone");

        SignIn(partner, "hash-2", "new-phone");

        oldPhone.IsRevoked.ShouldBeTrue();
        partner.Devices.Count.ShouldBe(2);
    }

    [Fact]
    public void Customer_can_stay_signed_in_on_several_devices()
    {
        var customer = NewUser();
        var phone = SignIn(customer, "hash-1", "phone");

        SignIn(customer, "hash-2", "tablet");

        phone.IsActiveAt(Now).ShouldBeTrue();
    }

    [Fact]
    public void Customer_who_starts_selling_keeps_only_the_phone_in_hand()
    {
        var user = NewUser();
        var phone = SignIn(user, "hash-1", "phone");
        SignIn(user, "hash-2", "tablet");
        var refreshedPhone = user.RotateRefreshToken("hash-1", "hash-3", Lifetime, "phone", "127.0.0.1", Now).Value;

        user.BecomePartner(phone.Id, Now).IsSuccess.ShouldBeTrue();

        user.Roles.ShouldBe([UserRole.Customer, UserRole.Partner]);
        user.RefreshTokens.Where(token => token.IsActiveAt(Now)).ShouldHaveSingleItem().ShouldBe(refreshedPhone);
        user.DomainEvents.OfType<UserRoleAddedDomainEvent>().ShouldHaveSingleItem().Role.ShouldBe(UserRole.Partner);
    }

    [Fact]
    public void Old_phone_that_was_signed_out_does_not_sign_out_the_new_one()
    {
        var partner = NewUser(UserRole.Partner);
        SignIn(partner, "hash-1", "old-phone");
        var newPhone = SignIn(partner, "hash-2", "new-phone");

        partner.RotateRefreshToken("hash-1", "hash-3", Lifetime, "old-phone", "127.0.0.1", Now).Error.ShouldBe(UserErrors.RefreshTokenInvalid);

        newPhone.IsActiveAt(Now).ShouldBeTrue();
    }

    [Fact]
    public void Partner_who_starts_buying_stays_signed_in_and_repeating_it_changes_nothing()
    {
        var partner = NewUser(UserRole.Partner);
        var phone = SignIn(partner, "hash-1", "phone");

        partner.BecomeCustomer(Now).IsSuccess.ShouldBeTrue();
        partner.BecomeCustomer(Now).IsSuccess.ShouldBeTrue();

        partner.Roles.ShouldBe([UserRole.Customer, UserRole.Partner]);
        phone.IsActiveAt(Now).ShouldBeTrue();
        partner.DomainEvents.OfType<UserRoleAddedDomainEvent>().ShouldHaveSingleItem();
    }

    [Fact]
    public void Staff_and_suspended_accounts_cannot_gain_a_marketplace_role()
    {
        var staff = User.CreateSuperAdmin(Email.Create("owner@example.com").Value, "hash", Now);
        staff.BecomeCustomer(Now).Error.ShouldBe(UserErrors.StaffCannotTrade);
        staff.BecomePartner(null, Now).Error.ShouldBe(UserErrors.StaffCannotTrade);
        staff.Roles.ShouldBe([UserRole.SuperAdmin]);

        var suspended = NewUser();
        suspended.Suspend("Fraud review", Guid.NewGuid(), Now);
        suspended.BecomePartner(null, Now).Error.ShouldBe(UserErrors.AccountSuspended);
        suspended.Roles.ShouldBe([UserRole.Customer]);
    }

    [Fact]
    public void Suspended_user_cannot_refresh()
    {
        var user = NewUser();
        SignIn(user, "hash-1", "device-a");

        user.Suspend("Fraud review", Guid.NewGuid(), Now);

        user.EnsureCanSignIn().Error.ShouldBe(UserErrors.AccountSuspended);
        user.RefreshTokens.ShouldAllBe(token => token.IsRevoked);
    }
}
