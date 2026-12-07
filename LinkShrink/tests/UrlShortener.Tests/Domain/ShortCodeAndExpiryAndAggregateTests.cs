using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.Events;
using LinkShrink.Domain.Services;
using LinkShrink.Domain.ValueObjects;
using Xunit;

namespace LinkShrink.Tests.Domain;

public sealed class ShortCodeAndExpiryAndAggregateTests
{
    [Fact]
    public void Base62_RoundTripsBoundaries()
    {
        Assert.Equal("0", Base62.Encode(0));
        Assert.Equal(0, Base62.Decode("0"));
        Assert.Equal("aZl8N0y58M7", Base62.Encode(long.MaxValue));
        Assert.Equal(long.MaxValue, Base62.Decode("aZl8N0y58M7"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc-123")]
    [InlineData("café")]
    [InlineData("123456789012")]
    [InlineData("zzzzzzzzzzz")]
    public void ShortCode_TryCreate_RejectsInvalidValues(string? value)
    {
        var ok = ShortCode.TryCreate(value, out var code, out _);

        Assert.False(ok);
        Assert.Null(code);
    }

    [Fact]
    public void Expiry_ValidatesTtlAndExpiresAtBoundaries()
    {
        var now = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

        Assert.False(Expiry.TryFromTtlSeconds(59, now, out _, out _));
        Assert.False(Expiry.TryFromTtlSeconds(31_536_001, now, out _, out _));
        Assert.True(Expiry.TryFromTtlSeconds(60, now, out var minExpiry, out _));
        Assert.Equal(now.AddSeconds(60), minExpiry!.ExpiresAt);

        Assert.False(Expiry.TryFromExpiresAt(now, now, out _, out _));
        Assert.False(Expiry.TryFromExpiresAt(now.AddSeconds(-1), now, out _, out _));
        Assert.True(Expiry.TryFromExpiresAt(now.AddSeconds(1), now, out var futureExpiry, out _));

        Assert.False(futureExpiry!.IsExpired(now));
        Assert.True(futureExpiry.IsExpired(now.AddSeconds(1)));
    }

    [Fact]
    public void ShortUrl_Create_LoadsAggregateAndRaisesCreatedDomainEvent()
    {
        var now = new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero);
        const long snowflakeId = 254_758_669_516_812_295L;
        var userId = Guid.Parse("3f1c9a52-7b1e-4c2a-9d0e-5a6f1b2c3d4e");
        var originalUrl = OriginalUrl.Create("https://example.com/path");
        Assert.True(Expiry.TryFromTtlSeconds(3600, now, out var expiry, out _));

        var shortUrl = ShortUrl.Create(snowflakeId, originalUrl, userId, expiry!, now);

        Assert.Equal(snowflakeId, shortUrl.Id);
        Assert.Equal("iONreVZsyP", shortUrl.ShortCode.Value);
        Assert.Equal("https://example.com/path", shortUrl.OriginalUrl.Value);
        Assert.Equal(userId, shortUrl.UserId);
        Assert.Equal(now, shortUrl.CreatedAt);
        Assert.Equal(now.AddSeconds(3600), shortUrl.Expiry.ExpiresAt);
        Assert.Equal(0, shortUrl.ClickCount);
        Assert.False(shortUrl.IsDisabled);
        Assert.True(shortUrl.IsActive(now));

        var createdEvent = Assert.Single(shortUrl.DomainEvents);
        var typedEvent = Assert.IsType<ShortUrlCreated>(createdEvent);
        Assert.Equal(snowflakeId, typedEvent.ShortUrlId);
        Assert.Equal("iONreVZsyP", typedEvent.ShortCode);
        Assert.Equal(userId, typedEvent.UserId);
    }

    [Fact]
    public void ShortUrl_Disable_SetsDisabledAndRaisesEventOnce()
    {
        var now = new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero);
        var userId = Guid.Parse("3f1c9a52-7b1e-4c2a-9d0e-5a6f1b2c3d4e");
        var shortUrl = ShortUrl.Create(12345, OriginalUrl.Create("https://example.com"), userId, Expiry.None, now);
        shortUrl.ClearDomainEvents();

        shortUrl.Disable(now.AddMinutes(1));
        shortUrl.Disable(now.AddMinutes(2));

        Assert.True(shortUrl.IsDisabled);
        Assert.False(shortUrl.IsActive(now.AddMinutes(1)));
        Assert.IsType<ShortUrlDisabled>(Assert.Single(shortUrl.DomainEvents));
    }
}
