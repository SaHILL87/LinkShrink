using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.ValueObjects;

namespace LinkShrink.Infrastructure.Persistence.DTO;

/// <summary>
/// Persistence DTO mapped to the <c>url_mappings</c> PostgreSQL table.
/// </summary>
public sealed class UrlMappingDto
{
    public long Id { get; set; }

    public string ShortCode { get; set; } = string.Empty;

    public string LongUrl { get; set; } = string.Empty;

    public byte[] LongUrlHash { get; set; } = [];

    public string UserId { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public long ClickCount { get; set; }

    public bool IsDisabled { get; set; }

    /// <summary>
    /// Creates a persistence DTO from a <see cref="ShortUrl"/> domain aggregate.
    /// </summary>
    public static UrlMappingDto FromDomain(ShortUrl shortUrl)
    {
        ArgumentNullException.ThrowIfNull(shortUrl);

        return new UrlMappingDto
        {
            Id = shortUrl.Id,
            ShortCode = shortUrl.ShortCode.Value,
            LongUrl = shortUrl.OriginalUrl.Value,
            LongUrlHash = shortUrl.OriginalUrl.Hash,
            UserId = shortUrl.UserId,
            CreatedAt = shortUrl.CreatedAt.ToUniversalTime(),
            ExpiresAt = shortUrl.Expiry.ExpiresAt?.ToUniversalTime(),
            ClickCount = shortUrl.ClickCount,
            IsDisabled = shortUrl.IsDisabled
        };
    }

    /// <summary>
    /// Rehydrates a <see cref="ShortUrl"/> domain aggregate from the persisted row.
    /// </summary>
    public ShortUrl ToDomain()
    {
        var shortCode = Domain.ValueObjects.ShortCode.Create(ShortCode);
        var originalUrl = OriginalUrl.Rehydrate(LongUrl, LongUrlHash);
        var expiry = Expiry.Rehydrate(ExpiresAt);

        return ShortUrl.Rehydrate(
            Id,
            shortCode,
            originalUrl,
            UserId,
            CreatedAt,
            expiry,
            ClickCount,
            IsDisabled);
    }
}
