using FluentValidation;
using Microsoft.Extensions.Options;

namespace HaritaGhar.Infrastructure.Persistence;

// Bridges FluentValidation into the options pipeline so configuration is validated with the same
// rules engine as request DTOs instead of a second style based on data annotations.
internal sealed class FluentValidateOptions<TOptions>(IValidator<TOptions> validator) : IValidateOptions<TOptions>
    where TOptions : class
{
    public ValidateOptionsResult Validate(string? name, TOptions options)
    {
        var result = validator.Validate(options);

        return result.IsValid
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(result.Errors.Select(error => error.ErrorMessage));
    }
}
