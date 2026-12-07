using System.Net.Mail;

namespace LinkShrink.Domain.ValueObjects;

public sealed class Email : IEquatable<Email>
{
    public const int MaxLength = 320;
    public const int MaxLocalPartLength = 64;

    private Email(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Email Create(string rawEmail)
    {
        if (!TryCreate(rawEmail, out var email, out var errorMessage))
        {
            throw new ArgumentException(errorMessage, nameof(rawEmail));
        }

        return email!;
    }

    public static bool TryCreate(string? rawEmail, out Email? email, out string? errorMessage)
    {
        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            email = null;
            errorMessage = "Email is required.";
            return false;
        }

        var normalized = rawEmail.Trim().ToLowerInvariant();
        if (normalized.Length > MaxLength)
        {
            email = null;
            errorMessage = $"Email must not exceed {MaxLength} characters.";
            return false;
        }

        foreach (var ch in normalized)
        {
            if (char.IsWhiteSpace(ch) || char.IsControl(ch))
            {
                email = null;
                errorMessage = "Email must not contain whitespace or control characters.";
                return false;
            }
        }

        var atIndex = normalized.IndexOf('@');
        if (atIndex <= 0 || atIndex != normalized.LastIndexOf('@') || atIndex == normalized.Length - 1)
        {
            email = null;
            errorMessage = "Email must be a valid email address.";
            return false;
        }

        var localPart = normalized[..atIndex];
        var domainPart = normalized[(atIndex + 1)..];
        if (localPart.Length > MaxLocalPartLength ||
            !domainPart.Contains('.') ||
            domainPart.StartsWith('.') ||
            domainPart.EndsWith('.') ||
            domainPart.Contains("..", StringComparison.Ordinal))
        {
            email = null;
            errorMessage = "Email must be a valid email address.";
            return false;
        }

        if (!MailAddress.TryCreate(normalized, out var parsed) ||
            !string.Equals(parsed.Address, normalized, StringComparison.Ordinal))
        {
            email = null;
            errorMessage = "Email must be a valid email address.";
            return false;
        }

        email = new Email(normalized);
        errorMessage = null;
        return true;
    }

    public static Email Rehydrate(string normalizedEmail)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedEmail);
        return new Email(normalizedEmail.Trim().ToLowerInvariant());
    }

    public bool Equals(Email? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as Email);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
