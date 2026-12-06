namespace LinkShrink.Api.Contracts.Requests;

public sealed record ShortenUrlRequest(
    string? LongUrl,
    long? TtlSeconds = null,
    DateTimeOffset? ExpiresAt = null);
