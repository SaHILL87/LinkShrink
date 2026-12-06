namespace LinkShrink.Application.Models;

public sealed record ShortenUrlCommand(
    string? LongUrl,
    long? TtlSeconds,
    DateTimeOffset? ExpiresAt,
    string UserId);
