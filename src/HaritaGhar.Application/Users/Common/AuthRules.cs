using FluentValidation;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Users;

namespace HaritaGhar.Application.Users.Common;

// Validation rules shared by every sign-in style command, so OTP and admin login cannot drift apart
// on what a valid device fingerprint looks like.
internal static class AuthRules
{
    public static IRuleBuilderOptions<T, string> ValidPhoneNumber<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Must(phone => PhoneNumber.Create(phone).IsSuccess)
            .WithMessage("Phone number must be a valid mobile number, for example +919876543210.");

    public static IRuleBuilderOptions<T, string> ValidDeviceFingerprint<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(Device.FingerprintMaxLength);
}
