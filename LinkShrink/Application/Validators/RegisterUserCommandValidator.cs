using LinkShrink.Application.Common;
using LinkShrink.Application.Models;
using LinkShrink.Domain.ValueObjects;

namespace LinkShrink.Application.Validators;

public sealed class RegisterUserCommandValidator
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 256;

    public ValidatedRegisterUserInput? Validate(
        RegisterUserCommand command,
        out AppError? error)
    {
        ArgumentNullException.ThrowIfNull(command);

        var fieldErrors = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        if (!Email.TryCreate(command.Email, out var email, out var emailError))
        {
            AddError(fieldErrors, "email", emailError!);
        }

        if (string.IsNullOrWhiteSpace(command.Password))
        {
            AddError(fieldErrors, "password", "Password is required.");
        }
        else if (command.Password.Length < MinPasswordLength)
        {
            AddError(fieldErrors, "password", $"Password must be at least {MinPasswordLength} characters.");
        }
        else if (command.Password.Length > MaxPasswordLength)
        {
            AddError(fieldErrors, "password", $"Password must not exceed {MaxPasswordLength} characters.");
        }

        if (fieldErrors.Count > 0)
        {
            error = AppError.Validation(
                "One or more validation errors occurred.",
                fieldErrors.ToDictionary(p => p.Key, p => p.Value.ToArray(), StringComparer.Ordinal));
            return null;
        }

        error = null;
        return new ValidatedRegisterUserInput(email!, command.Password!);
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

public sealed record ValidatedRegisterUserInput(Email Email, string Password);
