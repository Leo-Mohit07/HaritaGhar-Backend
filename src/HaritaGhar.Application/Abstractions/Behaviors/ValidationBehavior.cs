using FluentValidation;
using HaritaGhar.Domain.Common;
using MediatR;

namespace HaritaGhar.Application.Abstractions.Behaviors;

// Runs every FluentValidation validator for a request before its handler, so no handler ever sees
// unvalidated input. Failures come back as a Result instead of an exception, which keeps expected
// bad input out of error logs and lets the API return a proper 400 with every invalid field listed.
internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!validators.Any())
        {
            return await next(cancellationToken);
        }

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(validators.Select(validator => validator.ValidateAsync(context, cancellationToken)));

        List<Error> errors = [.. results
            .SelectMany(result => result.Errors)
            .Where(failure => failure is not null)
            .Select(failure => Error.Validation(failure.PropertyName, failure.ErrorMessage))
            .Distinct()];

        if (errors.Count == 0)
        {
            return await next(cancellationToken);
        }

        return CreateFailure(new ValidationError(errors));
    }

    // TResponse is either Result or Result<T>. For the generic case we have to call the matching
    // Failure factory through reflection because the value type is only known at runtime.
    private static TResponse CreateFailure(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)Result.Failure(error);
        }

        var failure = typeof(Result<>)
            .MakeGenericType(typeof(TResponse).GetGenericArguments()[0])
            .GetMethod(nameof(Result.Failure), [typeof(Error)])!;

        return (TResponse)failure.Invoke(null, [error])!;
    }
}
