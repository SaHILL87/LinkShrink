using LinkShrink.Application.Common;
using LinkShrink.Application.Handlers.Commands.Implementations;
using LinkShrink.Application.Handlers.Commands.Interfaces;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Models;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Domain.ValueObjects;
using LinkShrink.Infrastructure.IdGeneration.Implementations;
using LinkShrink.Infrastructure.IdGeneration.Interfaces;
using LinkShrink.Tests.Helpers;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LinkShrink.Tests.Application;

public sealed class ShortenUrlCommandHandlerTests
{
    private static readonly Guid TestUserId = Guid.Parse("3f1c9a52-7b1e-4c2a-9d0e-5a6f1b2c3d4e");

    [Fact]
    public async Task HandleAsync_CreatesAggregateReturnsSnowflakeAndShortUrl_AndIsIdempotent()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repository = new InMemoryShortUrlRepository(NullLogger<InMemoryShortUrlRepository>.Instance);
        var idGenerator = new SnowflakeIdGenerator(timeProvider, new ActiveLease(3));
        var settings = new TestSettings("http://localhost:5062", "localhost", []);
        var handler = new ShortenUrlCommandHandler(
            repository,
            idGenerator,
            settings,
            new ShortenUrlCommandValidator(settings),
            timeProvider,
            NullLogger<ShortenUrlCommandHandler>.Instance);

        var first = await handler.HandleAsync(
            new ShortenUrlCommand("HTTPS://Example.COM:443/Docs?b=2&a=1#top", 3600, null, TestUserId));

        Assert.True(first.IsSuccess);
        Assert.True(first.Value!.IsCreated);
        Assert.Equal("https://example.com/Docs?b=2&a=1", first.Value.LongUrl);
        Assert.Equal($"http://localhost:5062/{first.Value.ShortCode}", first.Value.ShortUrl);
        Assert.Equal(timeProvider.GetUtcNow().AddSeconds(3600), first.Value.ExpiresAt);

        var second = await handler.HandleAsync(
            new ShortenUrlCommand("https://example.com/Docs?b=2&a=1", null, null, TestUserId));

        Assert.True(second.IsSuccess);
        Assert.False(second.Value!.IsCreated);
        Assert.Equal(first.Value.Id, second.Value.Id);
        Assert.Equal(first.Value.ShortCode, second.Value.ShortCode);
    }

    [Fact]
    public async Task HandleAsync_ReplacesExpiredLinkWithNewSnowflakeId()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repository = new InMemoryShortUrlRepository(NullLogger<InMemoryShortUrlRepository>.Instance);
        var idGenerator = new SnowflakeIdGenerator(timeProvider, new ActiveLease(0));
        var settings = new TestSettings("http://localhost:5062", "localhost", []);
        var handler = new ShortenUrlCommandHandler(
            repository,
            idGenerator,
            settings,
            new ShortenUrlCommandValidator(settings),
            timeProvider,
            NullLogger<ShortenUrlCommandHandler>.Instance);

        var first = await handler.HandleAsync(
            new ShortenUrlCommand("https://example.com/ephemeral", 60, null, TestUserId));

        timeProvider.Advance(TimeSpan.FromSeconds(61));

        var second = await handler.HandleAsync(
            new ShortenUrlCommand("https://example.com/ephemeral", 120, null, TestUserId));

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.True(second.Value!.IsCreated);
        Assert.NotEqual(first.Value!.Id, second.Value.Id);
        Assert.NotEqual(first.Value.ShortCode, second.Value.ShortCode);
    }

    [Fact]
    public async Task HandleAsync_RetriesShortCodeCollisionUpToFiveTimes_ThenFailsWith503()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repo = new CollisionStubRepository(collisionsBeforeSuccess: 5);
        var idGenerator = new SequenceIdGenerator();
        var settings = new TestSettings("http://localhost:5062", "localhost", []);
        var handler = new ShortenUrlCommandHandler(
            repo,
            idGenerator,
            settings,
            new ShortenUrlCommandValidator(settings),
            timeProvider,
            NullLogger<ShortenUrlCommandHandler>.Instance);

        var result = await handler.HandleAsync(
            new ShortenUrlCommand("https://example.com/collide", null, null, TestUserId));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.ServiceUnavailable, result.Error!.Type);
        Assert.Equal(5, idGenerator.Calls);
    }

    [Fact]
    public async Task HandleAsync_RejectsMutuallyExclusiveTtlAndExpiresAt()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repository = new InMemoryShortUrlRepository(NullLogger<InMemoryShortUrlRepository>.Instance);
        var idGenerator = new SequenceIdGenerator();
        var settings = new TestSettings("http://localhost:5062", "localhost", []);
        var handler = new ShortenUrlCommandHandler(
            repository,
            idGenerator,
            settings,
            new ShortenUrlCommandValidator(settings),
            timeProvider,
            NullLogger<ShortenUrlCommandHandler>.Instance);

        var result = await handler.HandleAsync(
            new ShortenUrlCommand(
                "https://example.com/both",
                TtlSeconds: 600,
                ExpiresAt: timeProvider.GetUtcNow().AddHours(1),
                UserId: TestUserId));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        Assert.Equal(0, idGenerator.Calls);
    }

    [Fact]
    public async Task HandleAsync_ReturnsExistingWinner_OnIdempotencyConflictRace()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var now = timeProvider.GetUtcNow();
        var winner = ShortUrl.Create(
            987654321L,
            OriginalUrl.Create("https://example.com/race"),
            TestUserId,
            Expiry.None,
            now);

        var repo = new IdempotencyRaceStubRepository(winner);
        var idGenerator = new SequenceIdGenerator();
        var settings = new TestSettings("http://localhost:5062", "localhost", []);
        var handler = new ShortenUrlCommandHandler(
            repo,
            idGenerator,
            settings,
            new ShortenUrlCommandValidator(settings),
            timeProvider,
            NullLogger<ShortenUrlCommandHandler>.Instance);

        var result = await handler.HandleAsync(
            new ShortenUrlCommand("https://example.com/race", null, null, TestUserId));

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.IsCreated);
        Assert.Equal(winner.Id, result.Value.Id);
        Assert.Equal(winner.ShortCode.Value, result.Value.ShortCode);
        Assert.Equal(1, idGenerator.Calls);
    }

    [Fact]
    public async Task HandleAsync_Returns503_WhenSnowflakeThrowsInvalidOperationException()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repository = new InMemoryShortUrlRepository(NullLogger<InMemoryShortUrlRepository>.Instance);
        var idGenerator = new ThrowingIdGenerator();
        var settings = new TestSettings("http://localhost:5062", "localhost", []);
        var handler = new ShortenUrlCommandHandler(
            repository,
            idGenerator,
            settings,
            new ShortenUrlCommandValidator(settings),
            timeProvider,
            NullLogger<ShortenUrlCommandHandler>.Instance);

        var result = await handler.HandleAsync(
            new ShortenUrlCommand("https://example.com/fail-id", null, null, TestUserId));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.ServiceUnavailable, result.Error!.Type);
    }

    private sealed class ThrowingIdGenerator : IIdGenerator
    {
        public long NextId() => throw new SnowflakeIdGenerator.ClockMovedBackwardsException(10);
    }

    private sealed class IdempotencyRaceStubRepository(ShortUrl winner) : IShortUrlRepository
    {
        public Task<ShortUrl?> FindActiveByUserAndHashAsync(
            Guid userId,
            byte[] longUrlHash,
            DateTimeOffset now,
            CancellationToken cancellationToken = default) => Task.FromResult<ShortUrl?>(null);

        public Task<ShortUrl?> FindByShortCodeAsync(
            ShortCode shortCode,
            CancellationToken cancellationToken = default) => Task.FromResult<ShortUrl?>(null);

        public Task<ShortUrlInsertResult> InsertReplacingExpiredAsync(
            ShortUrl shortUrl,
            DateTimeOffset now,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ShortUrlInsertResult.IdempotencyConflict(winner));
    }

    private sealed class ActiveLease(long workerId) : IWorkerIdLease
    {
        public long WorkerId => workerId;
        public bool IsActive => true;
    }

    private sealed class SequenceIdGenerator : IIdGenerator
    {
        public int Calls { get; private set; }
        public long NextId() => ++Calls;
    }

    private sealed class CollisionStubRepository(int collisionsBeforeSuccess) : IShortUrlRepository
    {
        private int _attempts;

        public Task<ShortUrl?> FindActiveByUserAndHashAsync(
            Guid userId,
            byte[] longUrlHash,
            DateTimeOffset now,
            CancellationToken cancellationToken = default) => Task.FromResult<ShortUrl?>(null);

        public Task<ShortUrl?> FindByShortCodeAsync(
            ShortCode shortCode,
            CancellationToken cancellationToken = default) => Task.FromResult<ShortUrl?>(null);

        public Task<ShortUrlInsertResult> InsertReplacingExpiredAsync(
            ShortUrl shortUrl,
            DateTimeOffset now,
            CancellationToken cancellationToken = default)
        {
            _attempts++;
            return Task.FromResult(
                _attempts <= collisionsBeforeSuccess
                    ? ShortUrlInsertResult.ShortCodeCollision()
                    : ShortUrlInsertResult.Created(shortUrl));
        }
    }

    private sealed class TestSettings(
        string publicBaseUrl,
        string publicBaseHost,
        IReadOnlyCollection<string> blockedHosts) : IUrlShortenerSettings
    {
        public string PublicBaseUrl => publicBaseUrl;
        public string PublicBaseHost => publicBaseHost;
        public IReadOnlyCollection<string> BlockedHosts => blockedHosts;
    }
}
