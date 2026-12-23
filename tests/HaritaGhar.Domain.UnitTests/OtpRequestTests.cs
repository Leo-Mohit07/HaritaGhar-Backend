using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Domain.UnitTests;

public sealed class OtpRequestTests
{
    private const string Pepper = "unit-test-pepper-unit-test-pepper";
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
    private static readonly PhoneNumber Phone = PhoneNumber.Create("+919876543210").Value;

    private static OtpRequest NewRequest() =>
        OtpRequest.Create(Phone, "123456", Pepper, OtpPurpose.Login, OtpChannel.WhatsApp, "127.0.0.1", Now);

    [Fact]
    public void Correct_code_within_lifetime_verifies_once()
    {
        var otp = NewRequest();

        otp.Verify("123456", Pepper, Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        otp.Verify("123456", Pepper, Now.AddMinutes(2)).Error.ShouldBe(UserErrors.OtpAlreadyUsed);
    }

    [Fact]
    public void Code_expires_after_five_minutes() =>
        NewRequest().Verify("123456", Pepper, Now.AddMinutes(5).AddSeconds(1)).Error.ShouldBe(UserErrors.OtpExpired);

    [Fact]
    public void Third_wrong_attempt_locks_the_request_even_for_the_right_code()
    {
        var otp = NewRequest();

        otp.Verify("000000", Pepper, Now).Error.ShouldBe(UserErrors.InvalidOtp);
        otp.Verify("000001", Pepper, Now).Error.ShouldBe(UserErrors.InvalidOtp);
        otp.Verify("000002", Pepper, Now).Error.ShouldBe(UserErrors.OtpMaxAttemptsExceeded);
        otp.Verify("123456", Pepper, Now).Error.ShouldBe(UserErrors.OtpMaxAttemptsExceeded);
    }

    [Fact]
    public void Code_is_stored_hashed_and_pepper_matters()
    {
        var otp = NewRequest();

        otp.CodeHash.Hash.ShouldNotContain("123456");
        otp.Verify("123456", "a-different-pepper-a-different-pepper", Now).Error.ShouldBe(UserErrors.InvalidOtp);
    }

    [Fact]
    public void Requested_event_does_not_carry_the_code()
    {
        var otp = NewRequest();

        var domainEvent = otp.DomainEvents.OfType<OtpRequestedDomainEvent>().Single();
        domainEvent.ToString().ShouldNotContain("123456");
    }
}
