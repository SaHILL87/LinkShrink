using LinkShrink.Domain.Common;

namespace LinkShrink.Domain.Events;

public sealed record ShortUrlDisabled(
    long ShortUrlId,
    string ShortCode,
    string UserId,
    DateTimeOffset OccurredAt) : IDomainEvent;
