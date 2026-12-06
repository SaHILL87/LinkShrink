namespace LinkShrink.Api.Contracts.Responses;

public sealed record ShortenUrlResponse(
    long Id,
    string ShortCode,
    string ShortUrl,
    string LongUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt);
