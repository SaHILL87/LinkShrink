namespace LinkShrink.Application.Models;

public sealed record ShortenUrlResult(
    long Id,
    string ShortCode,
    string ShortUrl,
    string LongUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    bool IsCreated);
