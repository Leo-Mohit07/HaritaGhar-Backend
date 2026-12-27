using HaritaGhar.Domain.Common;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace HaritaGhar.API.Infrastructure;

// Every controller only translates HTTP to a command or query and a Result back to HTTP. Keeping that
// translation here means status code rules are decided once, not re-invented in each action.
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase(ISender sender) : ControllerBase
{
    protected ISender Sender { get; } = sender;

    // Remote IP as seen after forwarded-header processing. Stored with OTPs and sessions for abuse review.
    protected string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    protected IActionResult FromResult(Result result) => result.IsSuccess ? NoContent() : Problem(result.Error);

    protected IActionResult FromResult<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : Problem(result.Error);

    protected IActionResult Created<T>(Result<T> result, string location) => result.IsSuccess ? base.Created(location, result.Value) : Problem(result.Error);

    protected IActionResult Problem(Error error)
    {
        var statusCode = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, statusCode, title: error.Code, detail: error.Description);
        problem.Extensions["code"] = error.Code;

        // Field-level errors in the same shape as ASP.NET model validation, so clients parse one format.
        if (error is ValidationError validation)
        {
            problem.Extensions["errors"] = validation.Errors
                .GroupBy(item => item.Code)
                .ToDictionary(group => group.Key, group => group.Select(item => item.Description).ToArray());
        }

        return new ObjectResult(problem) { StatusCode = statusCode };
    }

    // Unknown names become 0, which no enum in the Domain uses, so FluentValidation's IsInEnum rule
    // turns a typo into a normal 400 instead of a model binding failure with a different error shape.
    protected static TEnum ParseEnum<TEnum>(string? value)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : default;
}
