namespace HaritaGhar.Domain.Common;

// Email is optional for customers and partners but is the login identity for admins, so it is
// normalised to lower case to stop the same inbox from registering twice with different casing.
public sealed class Email : ValueObject
{
    public const int MaxLength = 254;

    private Email(string value) => Value = value;

    public string Value { get; }

    public static Result<Email> Create(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Error.Validation("Email.Empty", "Email address is required.");
        }

        var normalised = raw.Trim().ToLowerInvariant();
        var atIndex = normalised.IndexOf('@');

        // Deliberately loose: real validation happens when we send a message to the address, and a
        // strict regex rejects valid addresses far more often than it catches typos.
        if (normalised.Length > MaxLength
            || atIndex <= 0
            || atIndex == normalised.Length - 1
            || normalised.IndexOf('.', atIndex) < 0)
        {
            return Error.Validation("Email.InvalidFormat", "Email address is not valid.");
        }

        return new Email(normalised);
    }

    protected override IEnumerable<object?> GetAtomicValues()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}
