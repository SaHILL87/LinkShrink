using LinkShrink.Domain.Common;

namespace LinkShrink.Domain.Events;

public sealed record ShortUrlDisabled(
    long ShortUrlId,
    string ShortCode,
    Guid UserId,
    DateTimeOffset OccurredAt) : IDomainEvent;
