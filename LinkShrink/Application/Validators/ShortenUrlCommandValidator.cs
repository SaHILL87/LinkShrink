using LinkShrink.Application.Common;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Models;
using LinkShrink.Domain.ValueObjects;

namespace LinkShrink.Application.Validators;

public sealed class ShortenUrlCommandValidator
{
    private readonly IUrlShortenerSettings _settings;

    public ShortenUrlCommandValidator(IUrlShortenerSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public ValidatedShortenUrlInput? Validate(
        ShortenUrlCommand command,
        DateTimeOffset now,
        out AppError? error)
    {
        ArgumentNullException.ThrowIfNull(command);

        var fieldErrors = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(command.UserId))
        {
            AddError(fieldErrors, "userId", "Owner identity is required.");
        }

        if (!OriginalUrl.TryCreate(
                command.LongUrl,
                _settings.PublicBaseHost,
                _settings.BlockedHosts,
                out var originalUrl,
                out var urlError))
        {
            AddError(fieldErrors, "longUrl", urlError!);
        }

        Expiry? expiry = null;
        if (command.TtlSeconds.HasValue && command.ExpiresAt.HasValue)
        {
            AddError(fieldErrors, "ttlSeconds", "Provide either ttlSeconds or expiresAt, not both.");
            AddError(fieldErrors, "expiresAt", "Provide either ttlSeconds or expiresAt, not both.");
        }
        else if (command.TtlSeconds.HasValue)
        {
            if (!Expiry.TryFromTtlSeconds(command.TtlSeconds.Value, now, out expiry, out var ttlError))
            {
                AddError(fieldErrors, "ttlSeconds", ttlError!);
            }
        }
        else if (command.ExpiresAt.HasValue)
        {
            if (!Expiry.TryFromExpiresAt(command.ExpiresAt.Value, now, out expiry, out var expiresError))
            {
                AddError(fieldErrors, "expiresAt", expiresError!);
            }
        }
        else
        {
            expiry = Expiry.None;
        }

        if (fieldErrors.Count > 0)
        {
            var readonlyErrors = fieldErrors.ToDictionary(
                pair => pair.Key,
                pair => pair.Value.ToArray(),
                StringComparer.Ordinal);

            error = AppError.Validation("One or more validation errors occurred.", readonlyErrors);
            return null;
        }

        error = null;
        return new ValidatedShortenUrlInput(originalUrl!, expiry!);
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

public sealed record ValidatedShortenUrlInput(OriginalUrl OriginalUrl, Expiry Expiry);
