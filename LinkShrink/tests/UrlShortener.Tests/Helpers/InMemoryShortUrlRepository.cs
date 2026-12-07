using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace LinkShrink.Tests.Helpers;

/// <summary>
/// In-memory repository fake for tests that exercise URL shortening without PostgreSQL.
/// </summary>
public sealed class InMemoryShortUrlRepository : IShortUrlRepository
{
    private readonly Lock _sync = new();
    private readonly Dictionary<string, ShortUrl> _byShortCode = new(StringComparer.Ordinal);
    private readonly Dictionary<(Guid UserId, string HashHex), ShortUrl> _activeByUserAndHash = new();
    private readonly ILogger<InMemoryShortUrlRepository> _logger;

    public InMemoryShortUrlRepository(ILogger<InMemoryShortUrlRepository> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task<ShortUrl?> FindActiveByUserAndHashAsync(
        Guid userId,
        byte[] longUrlHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = (userId, Convert.ToHexString(longUrlHash));

        lock (_sync)
        {
            if (_activeByUserAndHash.TryGetValue(key, out var existing))
            {
                if (existing.IsActive(now))
                {
                    _logger.LogDebug(
                        "In-memory repository lookup hit active mapping {ShortCode} ({ShortUrlId}) for user {UserId}.",
                        existing.ShortCode.Value,
                        existing.Id,
                        userId);
                    return Task.FromResult<ShortUrl?>(Clone(existing));
                }

                _activeByUserAndHash.Remove(key);
            }
        }

        _logger.LogDebug("In-memory repository lookup missed active mapping for user {UserId}.", userId);
        return Task.FromResult<ShortUrl?>(null);
    }

    public Task<ShortUrl?> FindByShortCodeAsync(
        ShortCode shortCode,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(shortCode);

        lock (_sync)
        {
            if (_byShortCode.TryGetValue(shortCode.Value, out var existing))
            {
                return Task.FromResult<ShortUrl?>(Clone(existing));
            }
        }

        return Task.FromResult<ShortUrl?>(null);
    }

    public Task<ShortUrlInsertResult> InsertReplacingExpiredAsync(
        ShortUrl shortUrl,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(shortUrl);

        var hashKey = (shortUrl.UserId, Convert.ToHexString(shortUrl.OriginalUrl.HashSpan));

        lock (_sync)
        {
            if (_byShortCode.ContainsKey(shortUrl.ShortCode.Value))
            {
                return Task.FromResult(ShortUrlInsertResult.ShortCodeCollision());
            }

            if (_activeByUserAndHash.TryGetValue(hashKey, out var existing))
            {
                if (existing.IsActive(now))
                {
                    return Task.FromResult(ShortUrlInsertResult.IdempotencyConflict(Clone(existing)));
                }

                // Retire expired active-index entry while keeping historical record by short code.
                _activeByUserAndHash.Remove(hashKey);
            }

            var stored = Clone(shortUrl);
            _byShortCode[stored.ShortCode.Value] = stored;
            _activeByUserAndHash[hashKey] = stored;

            _logger.LogInformation(
                "In-memory repository stored ShortUrl {ShortUrlId} ({ShortCode}) -> {LongUrl}.",
                stored.Id,
                stored.ShortCode.Value,
                stored.OriginalUrl.Value);

            return Task.FromResult(ShortUrlInsertResult.Created(Clone(stored)));
        }
    }

    private static ShortUrl Clone(ShortUrl source)
    {
        var originalUrl = OriginalUrl.Rehydrate(source.OriginalUrl.Value, source.OriginalUrl.Hash);
        var shortCode = ShortCode.Create(source.ShortCode.Value);
        var expiry = Expiry.Rehydrate(source.Expiry.ExpiresAt);

        return ShortUrl.Rehydrate(
            source.Id,
            shortCode,
            originalUrl,
            source.UserId,
            source.CreatedAt,
            expiry,
            source.ClickCount,
            source.IsDisabled);
    }
}
