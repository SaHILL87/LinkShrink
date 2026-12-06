using LinkShrink.Domain.Common;

namespace LinkShrink.Domain.Events;

public sealed record ShortUrlCreated(
    long ShortUrlId,
    string ShortCode,
    string LongUrl,
    string UserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset OccurredAt) : IDomainEvent;
