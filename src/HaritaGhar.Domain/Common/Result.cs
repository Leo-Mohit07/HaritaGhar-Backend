namespace HaritaGhar.Domain.Common;

// Outcome of an operation that either succeeds or fails with a typed Error. Living in the Domain
// lets aggregates report rule violations (for example "address limit reached") without exceptions.
public class Result
{
    protected Result(bool isSuccess, Error error)
    {
        // A success carrying an error, or a failure without one, is a programming mistake rather
        // than a business outcome, so we fail loudly instead of letting corrupted state travel.
        if (isSuccess && error != Error.None)
        {
            throw new InvalidOperationException("A successful result cannot carry an error.");
        }

        if (!isSuccess && error == Error.None)
        {
            throw new InvalidOperationException("A failed result must carry an error.");
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public Error Error { get; }

    public static Result Success() => new(true, Error.None);

    public static Result Failure(Error error) => new(false, error);

    public static Result<TValue> Success<TValue>(TValue value) => Result<TValue>.Success(value);

    public static Result<TValue> Failure<TValue>(Error error) => Result<TValue>.Failure(error);

    public static implicit operator Result(Error error) => Failure(error);
}

// Reading Value on a failure throws on purpose, which forces callers to check IsSuccess first
// rather than letting a null silently flow through the rest of the request.
public sealed class Result<TValue> : Result
{
    private readonly TValue? _value;

    private Result(bool isSuccess, Error error, TValue? value)
        : base(isSuccess, error) => _value = value;

    public TValue Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"Cannot read the value of a failed result. Error: {Error}");

    public static Result<TValue> Success(TValue value) => new(true, Error.None, value);

    public static new Result<TValue> Failure(Error error) => new(false, error, default);

    // These conversions keep handlers short: "return dto;" or "return CustomerErrors.NotFound;".
    public static implicit operator Result<TValue>(TValue value) => Success(value);

    public static implicit operator Result<TValue>(Error error) => Failure(error);
}
