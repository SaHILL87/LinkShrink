using LinkShrink.Infrastructure.IdGeneration.Implementations;
using LinkShrink.Infrastructure.IdGeneration.Interfaces;
using LinkShrink.Tests.Helpers;
using Xunit;

namespace LinkShrink.Tests.Domain;

public sealed class SnowflakeIdGeneratorTests
{
    [Fact]
    public void NextId_GeneratesMonotonicIdsWithExpectedBitFields()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var lease = new TestWorkerIdLease(workerId: 3, isActive: true);
        var generator = new SnowflakeIdGenerator(timeProvider, lease, SnowflakeIdGenerator.DefaultCustomEpoch);

        var first = generator.NextId();
        var second = generator.NextId();

        Assert.True(second > first);
        Assert.Equal(3, generator.ExtractWorker(first));
        Assert.Equal(0, generator.ExtractSequence(first));
        Assert.Equal(1, generator.ExtractSequence(second));
        Assert.Equal(timeProvider.GetUtcNow().ToUnixTimeMilliseconds(), generator.ExtractTimestamp(first));
    }

    [Fact]
    public void NextId_ThrowsClockMovedBackwards_OnSmallAndLargeRollback()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 10, TimeSpan.Zero));
        var lease = new TestWorkerIdLease(workerId: 0, isActive: true);
        var generator = new SnowflakeIdGenerator(timeProvider, lease);

        _ = generator.NextId();

        timeProvider.Advance(TimeSpan.FromMilliseconds(-2));
        Assert.Throws<SnowflakeIdGenerator.ClockMovedBackwardsException>(() => generator.NextId());

        timeProvider.Advance(TimeSpan.FromMilliseconds(-10));
        Assert.Throws<SnowflakeIdGenerator.ClockMovedBackwardsException>(() => generator.NextId());
    }

    [Fact]
    public void NextId_ThrowsWhenWorkerLeaseBecomesInactive()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var lease = new TestWorkerIdLease(workerId: 1, isActive: true);
        var generator = new SnowflakeIdGenerator(timeProvider, lease);

        lease.IsActive = false;

        Assert.Throws<InvalidOperationException>(() => generator.NextId());
    }

    private sealed class TestWorkerIdLease(long workerId, bool isActive) : IWorkerIdLease
    {
        public long WorkerId { get; set; } = workerId;

        public bool IsActive { get; set; } = isActive;
    }
}
