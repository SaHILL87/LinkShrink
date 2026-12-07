using LinkShrink.Application.Common;
using LinkShrink.Application.Models;
using LinkShrink.Domain.ValueObjects;

namespace LinkShrink.Application.Validators;

public sealed class LoginCommandValidator
{
    public ValidatedLoginInput? Validate(
        LoginCommand command,
        out AppError? error)
    {
        ArgumentNullException.ThrowIfNull(command);

        var fieldErrors = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        if (!Email.TryCreate(command.Email, out var email, out var emailError))
        {
            AddError(fieldErrors, "email", emailError!);
        }

        if (string.IsNullOrEmpty(command.Password))
        {
            AddError(fieldErrors, "password", "Password is required.");
        }

        if (fieldErrors.Count > 0)
        {
            error = AppError.Validation(
                "One or more validation errors occurred.",
                fieldErrors.ToDictionary(p => p.Key, p => p.Value.ToArray(), StringComparer.Ordinal));
            return null;
        }

        error = null;
        return new ValidatedLoginInput(email!, command.Password!);
    }

    private static void AddError(
        Dictionary<string, List<string>> fieldErrors,
        string field,
        string message)
    {
        if (!fieldErrors.TryGetValue(field, out var messages))
        {
            messages = [];
            fieldErrors[field] = messages;
        }

        messages.Add(message);
    }
}

public sealed record ValidatedLoginInput(Email Email, string Password);
