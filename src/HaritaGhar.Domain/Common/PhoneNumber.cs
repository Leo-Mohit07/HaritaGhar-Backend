using System.Text.RegularExpressions;

namespace HaritaGhar.Domain.Common;

// Phone numbers are the primary identity for customers and partners and the address for WhatsApp
// messages, so we normalise them to E.164 once here. Without this, "+91 98765-43210" and
// "919876543210" would be treated as two different accounts.
public sealed partial class PhoneNumber : ValueObject
{
    public const int MaxLength = 16;

    private PhoneNumber(string value) => Value = value;

    public string Value { get; }

    public static Result<PhoneNumber> Create(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Error.Validation("PhoneNumber.Empty", "Phone number is required.");
        }

        var normalised = SeparatorsRegex().Replace(raw.Trim(), string.Empty);

        // Most users in India type a bare ten digit mobile number, so we assume the +91 prefix for that
        // shape only. Anything else must already carry its country code.
        if (IndianMobileRegex().IsMatch(normalised))
        {
            normalised = "+91" + normalised;
        }
        else if (!normalised.StartsWith('+'))
        {
            normalised = "+" + normalised;
        }

        if (!E164Regex().IsMatch(normalised))
        {
            return Error.Validation("PhoneNumber.InvalidFormat", "Phone number must be in international format, for example +919876543210.");
        }

        return new PhoneNumber(normalised);
    }

    // WhatsApp Cloud API expects the number without the leading plus sign.
    public string WithoutPlus() => Value[1..];

    // Used in API responses and logs so full numbers do not leak into screenshots or log files.
    public string Masked() =>
        Value.Length <= 7 ? new string('*', Value.Length) : Value[..3] + new string('*', Value.Length - 7) + Value[^4..];

    protected override IEnumerable<object?> GetAtomicValues()
    {
        yield return Value;
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"[\s\-\(\)]", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex SeparatorsRegex();

    [GeneratedRegex(@"^[6-9]\d{9}$", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex IndianMobileRegex();

    [GeneratedRegex(@"^\+[1-9]\d{6,14}$", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex E164Regex();
}
