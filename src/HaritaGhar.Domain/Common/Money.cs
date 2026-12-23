namespace HaritaGhar.Domain.Common;

// Every price, rental fee and contract amount in the platform uses this one type. Amounts are stored
// as whole paise rather than decimal rupees so additions, splits and refunds are always exact, and so
// they line up with Razorpay, which also works in the smallest currency unit.
public sealed class Money : ValueObject
{
    public const string DefaultCurrency = "INR";

    private Money(long amountInPaise, string currency)
    {
        AmountInPaise = amountInPaise;
        Currency = currency;
    }

    public long AmountInPaise { get; }

    public string Currency { get; }

    public bool IsZero => AmountInPaise == 0;

    public static Result<Money> Create(long amountInPaise, string currency = DefaultCurrency)
    {
        if (amountInPaise < 0)
        {
            return Error.Validation("Money.NegativeAmount", "A monetary amount cannot be negative.");
        }

        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
        {
            return Error.Validation("Money.InvalidCurrency", "Currency must be a three letter ISO code.");
        }

        return new Money(amountInPaise, currency.Trim().ToUpperInvariant());
    }

    public static Money Zero(string currency = DefaultCurrency) => new(0, currency);

    // Used when rebuilding a value that was already validated once, for example by EF Core.
    public static Money FromValidated(long amountInPaise, string currency) => new(amountInPaise, currency);

    public decimal ToRupees() => AmountInPaise / 100m;

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(AmountInPaise + other.AmountInPaise, Currency);
    }

    // Subtraction may go negative (discounts, refunds); deciding whether a negative total is allowed
    // is a business rule for the caller, not for the arithmetic.
    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(AmountInPaise - other.AmountInPaise, Currency);
    }

    public Money Multiply(int quantity) => new(checked(AmountInPaise * quantity), Currency);

    // Mixing currencies can only happen through a bug, so this throws rather than returning a Result.
    private void EnsureSameCurrency(Money other)
    {
        if (Currency != other.Currency)
        {
            throw new InvalidOperationException($"Cannot combine amounts in {Currency} and {other.Currency}.");
        }
    }

    public static Money operator +(Money left, Money right) => left.Add(right);

    public static Money operator -(Money left, Money right) => left.Subtract(right);

    protected override IEnumerable<object?> GetAtomicValues()
    {
        yield return AmountInPaise;
        yield return Currency;
    }

    public override string ToString() => $"{ToRupees():F2} {Currency}";
}
