using System.Diagnostics;
using HaritaGhar.Domain.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace HaritaGhar.Application.Abstractions.Behaviors;

// One place that records how every request ended and how long it took. Business failures are logged
// as warnings with their error code, which makes "why did checkout fail for this user" answerable
// from logs alone. Slow requests are flagged so we notice a missing index before users complain.
internal sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private static readonly TimeSpan SlowRequestThreshold = TimeSpan.FromMilliseconds(500);

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var startedAt = Stopwatch.GetTimestamp();

        var response = await next(cancellationToken);

        var elapsed = Stopwatch.GetElapsedTime(startedAt);

        if (response.IsFailure)
        {
            logger.LogWarning(
                "{RequestName} failed with {ErrorCode} in {ElapsedMilliseconds} ms",
                requestName,
                response.Error.Code,
                (long)elapsed.TotalMilliseconds);
        }
        else
        {
            logger.LogInformation("{RequestName} completed in {ElapsedMilliseconds} ms", requestName, (long)elapsed.TotalMilliseconds);
        }

        if (elapsed > SlowRequestThreshold)
        {
            logger.LogWarning(
                "{RequestName} was slow: {ElapsedMilliseconds} ms (threshold {ThresholdMilliseconds} ms)",
                requestName,
                (long)elapsed.TotalMilliseconds,
                (long)SlowRequestThreshold.TotalMilliseconds);
        }

        return response;
    }
}
