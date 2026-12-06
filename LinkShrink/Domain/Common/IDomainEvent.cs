namespace LinkShrink.Domain.Common;

public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
