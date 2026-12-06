using LinkShrink.Domain.Services;

namespace LinkShrink.Domain.ValueObjects;

public sealed record ShortCode
{
    public const int MaxLength = 11;

    private ShortCode(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static ShortCode FromId(long id)
    {
        var encoded = Base62.Encode(id);
        return new ShortCode(encoded);
    }

    public static ShortCode Create(string value)
    {
        if (!TryCreate(value, out var shortCode, out var errorMessage))
        {
            throw new ArgumentException(errorMessage, nameof(value));
        }

        return shortCode!;
    }

    public static bool TryCreate(string? value, out ShortCode? shortCode, out string? errorMessage)
    {
        if (string.IsNullOrEmpty(value))
        {
            shortCode = null;
            errorMessage = "Short code is required.";
            return false;
        }

        if (value.Length > MaxLength)
        {
            shortCode = null;
            errorMessage = $"Short code must not exceed {MaxLength} characters.";
            return false;
        }

        foreach (var ch in value)
        {
            var isAsciiBase62 = (ch >= '0' && ch <= '9')
                || (ch >= 'a' && ch <= 'z')
                || (ch >= 'A' && ch <= 'Z');

            if (!isAsciiBase62)
            {
                shortCode = null;
                errorMessage = "Short code must contain only ASCII Base62 characters (0-9, a-z, A-Z).";
                return false;
            }
        }

        try
        {
            _ = Base62.Decode(value);
        }
        catch (ArgumentException ex)
        {
            shortCode = null;
            errorMessage = ex.Message;
            return false;
        }

        shortCode = new ShortCode(value);
        errorMessage = null;
        return true;
    }

    public long ToId() => Base62.Decode(Value);

    public override string ToString() => Value;
}
