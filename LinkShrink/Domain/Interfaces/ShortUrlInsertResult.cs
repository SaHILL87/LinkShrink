using LinkShrink.Domain.Aggregates;

namespace LinkShrink.Domain.Interfaces;

public sealed class ShortUrlInsertResult
{
    private ShortUrlInsertResult(ShortUrlInsertOutcome outcome, ShortUrl? shortUrl)
    {
        Outcome = outcome;
        ShortUrl = shortUrl;
    }

    public ShortUrlInsertOutcome Outcome { get; }

    public ShortUrl? ShortUrl { get; }

    public static ShortUrlInsertResult Created(ShortUrl shortUrl) =>
        new(ShortUrlInsertOutcome.Created, shortUrl ?? throw new ArgumentNullException(nameof(shortUrl)));

    public static ShortUrlInsertResult IdempotencyConflict(ShortUrl winner) =>
        new(ShortUrlInsertOutcome.IdempotencyConflict, winner ?? throw new ArgumentNullException(nameof(winner)));

    public static ShortUrlInsertResult ShortCodeCollision() =>
        new(ShortUrlInsertOutcome.ShortCodeCollision, null);

    public static ShortUrlInsertResult ExpiredDuplicateRace() =>
        new(ShortUrlInsertOutcome.ExpiredDuplicateRace, null);
}

public enum ShortUrlInsertOutcome
{
    Created,
    IdempotencyConflict,
    ShortCodeCollision,
    ExpiredDuplicateRace
}
