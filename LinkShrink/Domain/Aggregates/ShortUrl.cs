using LinkShrink.Domain.Common;
using LinkShrink.Domain.Events;
using LinkShrink.Domain.ValueObjects;

namespace LinkShrink.Domain.Aggregates;

public sealed class ShortUrl : AggregateRoot<long>
{
    private ShortUrl()
    {
    }

    private ShortUrl(
        long id,
        ShortCode shortCode,
        OriginalUrl originalUrl,
        Guid userId,
        DateTimeOffset createdAt,
        Expiry expiry,
        long clickCount,
        bool isDisabled)
        : base(id)
    {
        ShortCode = shortCode;
        OriginalUrl = originalUrl;
        UserId = userId;
        CreatedAt = createdAt.ToUniversalTime();
        Expiry = expiry;
        ClickCount = clickCount;
        IsDisabled = isDisabled;
    }

    public ShortCode ShortCode { get; private set; } = default!;

    public OriginalUrl OriginalUrl { get; private set; } = default!;

    public Guid UserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Expiry Expiry { get; private set; } = Expiry.None;

    public long ClickCount { get; private set; }

    public bool IsDisabled { get; private set; }

    public static ShortUrl Create(
        long id,
        OriginalUrl originalUrl,
        Guid userId,
        Expiry expiry,
        DateTimeOffset now)
    {
        if (id < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(id), "Snowflake ID must be non-negative.");
        }

        ArgumentNullException.ThrowIfNull(originalUrl);
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("Owner user ID is required.", nameof(userId));
        }

        ArgumentNullException.ThrowIfNull(expiry);

        var utcNow = now.ToUniversalTime();
        if (expiry.IsExpired(utcNow))
        {
            throw new ArgumentException("Expiry timestamp must be in the future.", nameof(expiry));
        }

        var shortCode = ShortCode.FromId(id);
        var shortUrl = new ShortUrl(
            id,
            shortCode,
            originalUrl,
            userId,
            utcNow,
            expiry,
            clickCount: 0,
            isDisabled: false);

        shortUrl.AddDomainEvent(new ShortUrlCreated(
            shortUrl.Id,
            shortUrl.ShortCode.Value,
            shortUrl.OriginalUrl.Value,
            shortUrl.UserId,
            shortUrl.CreatedAt,
            shortUrl.Expiry.ExpiresAt,
            utcNow));

        return shortUrl;
    }

    public static ShortUrl Rehydrate(
        long id,
        ShortCode shortCode,
        OriginalUrl originalUrl,
        Guid userId,
        DateTimeOffset createdAt,
        Expiry expiry,
        long clickCount,
        bool isDisabled)
    {
        ArgumentNullException.ThrowIfNull(shortCode);
        ArgumentNullException.ThrowIfNull(originalUrl);
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("Owner user ID is required.", nameof(userId));
        }

        ArgumentNullException.ThrowIfNull(expiry);

        return new ShortUrl(
            id,
            shortCode,
            originalUrl,
            userId,
            createdAt,
            expiry,
            clickCount,
            isDisabled);
    }

    public bool IsActive(DateTimeOffset now) => !IsDisabled && !Expiry.IsExpired(now);

    public void Disable(DateTimeOffset now)
    {
        if (IsDisabled)
        {
            return;
        }

        var utcNow = now.ToUniversalTime();
        IsDisabled = true;
        AddDomainEvent(new ShortUrlDisabled(Id, ShortCode.Value, UserId, utcNow));
    }
}
