namespace HaritaGhar.Domain.Common;

// Value objects have no identity: two instances are equal when all their parts are equal.
// Wrapping primitives such as phone numbers or money in their own types lets the compiler stop us
// from passing a raw string where a validated phone number is expected.
public abstract class ValueObject : IEquatable<ValueObject>
{
    // Implementations must yield their parts in a fixed order because equality and hashing rely on it.
    protected abstract IEnumerable<object?> GetAtomicValues();

    public bool Equals(ValueObject? other) =>
        other is not null
        && other.GetType() == GetType()
        && GetAtomicValues().SequenceEqual(other.GetAtomicValues());

    public override bool Equals(object? obj) => obj is ValueObject other && Equals(other);

    public override int GetHashCode() =>
        GetAtomicValues().Aggregate(0, (hash, value) => HashCode.Combine(hash, value?.GetHashCode() ?? 0));

    public static bool operator ==(ValueObject? left, ValueObject? right) => left?.Equals(right) ?? right is null;

    public static bool operator !=(ValueObject? left, ValueObject? right) => !(left == right);
}
