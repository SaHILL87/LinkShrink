using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.ValueObjects;

namespace LinkShrink.Domain.Interfaces;

public interface IShortUrlRepository
{
    Task<ShortUrl?> FindActiveByUserAndHashAsync(
        string userId,
        byte[] longUrlHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    Task<ShortUrl?> FindByShortCodeAsync(
        ShortCode shortCode,
        CancellationToken cancellationToken = default);

    Task<ShortUrlInsertResult> InsertReplacingExpiredAsync(
        ShortUrl shortUrl,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}
