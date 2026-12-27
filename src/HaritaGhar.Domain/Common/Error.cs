namespace HaritaGhar.Domain.Common;

// The kind of failure decides how the API translates it to HTTP, so handlers never have to know
// about status codes and controllers never have to inspect error codes by string.
public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Unauthorized = 4,
    Forbidden = 5,
    TooManyRequests = 6,

    // A service we depend on is down or not set up. Trying again later may work.
    Unavailable = 7
}

// Expected business failures are returned as values instead of thrown, so callers are forced to
// handle them and exceptions stay reserved for genuine infrastructure faults.
// Codes use "Aggregate.Reason" naming, for example "Customer.NotFound", so clients can translate them.
public record Error(string Code, string Description, ErrorType Type = ErrorType.Failure)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    public static readonly Error NullValue = new("General.NullValue", "A required value was not provided.", ErrorType.Validation);

    public static Error Failure(string code, string description) => new(code, description);

    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);

    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);

    public static Error Unauthorized(string code, string description) => new(code, description, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);

    public static Error TooManyRequests(string code, string description) => new(code, description, ErrorType.TooManyRequests);

    public static Error Unavailable(string code, string description) => new(code, description, ErrorType.Unavailable);

    public override string ToString() => $"{Code}: {Description}";
}

// Carries every failed rule from FluentValidation at once, so a client can highlight all invalid
// fields in a single round trip instead of fixing them one at a time.
public sealed record ValidationError(IReadOnlyCollection<Error> Errors)
    : Error("Validation.Failed", "One or more validation errors occurred.", ErrorType.Validation);
