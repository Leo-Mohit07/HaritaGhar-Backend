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
    public void Suspended_user_cannot_refresh()
    {
        var user = NewUser();
        SignIn(user, "hash-1", "device-a");

        user.Suspend("Fraud review", Guid.NewGuid(), Now);

        user.EnsureCanSignIn().Error.ShouldBe(UserErrors.AccountSuspended);
        user.RefreshTokens.ShouldAllBe(token => token.IsRevoked);
    }
}
