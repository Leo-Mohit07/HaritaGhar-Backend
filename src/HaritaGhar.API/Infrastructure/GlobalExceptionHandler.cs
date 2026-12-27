using System.Data.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.API.Infrastructure;

// Last line of defence for exceptions, which in this codebase mean infrastructure faults rather than
// business rule failures (those come back as Result). Internal details never reach the client; the
// correlation id lets support find the full stack trace in the logs.
internal sealed class GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            // Two requests changed the same record at once (xmin check). Retrying is the right fix.
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "General.ConcurrencyConflict",
                "This record was changed by another request. Please reload and try again."),

            // Two requests inserted the same unique value at once, for example a double-tapped checkout.
            // 23505 is PostgreSQL's unique violation; the retry finds the row the other request saved.
            DbUpdateException { InnerException: DbException { SqlState: "23505" } } => (StatusCodes.Status409Conflict, "General.ConcurrencyConflict",
                "This record was just created by another request. Please reload and try again."),
            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested => (499, "General.RequestCancelled",
                "The request was cancelled."),
            _ => (StatusCodes.Status500InternalServerError, "General.ServerError",
                "Something went wrong on our side. Please contact support with the correlation id.")
        };

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning(exception, "Request {Method} {Path} ended with {StatusCode}", httpContext.Request.Method, httpContext.Request.Path, statusCode);
        }

        httpContext.Response.StatusCode = statusCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Extensions = { ["code"] = title }
            }
        });
    }
}
