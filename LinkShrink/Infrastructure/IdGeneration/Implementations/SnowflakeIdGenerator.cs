using LinkShrink.Application.Interfaces;
using LinkShrink.Infrastructure.IdGeneration.Interfaces;

namespace LinkShrink.Infrastructure.IdGeneration.Implementations;

public sealed class SnowflakeIdGenerator : IIdGenerator
{
    private const long WorkerIdBits = 10;
    private const long SequenceBits = 12;
    private const long MaximumWorkerId = (1L << (int)WorkerIdBits) - 1;
    private const long MaximumSequence = (1L << (int)SequenceBits) - 1;
    private const int WorkerIdShift = (int)SequenceBits;
    private const int TimestampShift = (int)(WorkerIdBits + SequenceBits);
    private const long MaximumClockDriftMilliseconds = 5;
    public const long DefaultCustomEpoch = 1_735_689_600_000;

    private readonly object _sync = new();
    private readonly TimeProvider _timeProvider;
    private readonly IWorkerIdLease _workerIdLease;
    private readonly long _workerId;
    private readonly long _customEpoch;
    private long _sequence;
    private long _lastTimestamp = -1;

    public SnowflakeIdGenerator(
        TimeProvider timeProvider,
        IWorkerIdLease workerIdLease,
        long customEpoch = DefaultCustomEpoch)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _workerIdLease = workerIdLease ?? throw new ArgumentNullException(nameof(workerIdLease));
        _workerId = workerIdLease.WorkerId;
        _customEpoch = customEpoch;

        if (_workerId > MaximumWorkerId || _workerId < 0)
        {
            throw new ArgumentException(
                $"app.snowflake.worker-id should be between 0 - {MaximumWorkerId} got {_workerId}!");
        }

        if (_customEpoch <= 0 || _customEpoch > CurrentTimeMilliseconds())
        {
            throw new ArgumentException(
                $"app.snowflake.epoch must be a positive value in the past (got {_customEpoch})");
        }

        EnsureLeaseActive();
    }

    public long NextId()
    {
        lock (_sync)
        {
            EnsureLeaseActive();
            var now = CurrentTimeMilliseconds();

            if (now < _lastTimestamp)
            {
                var drift = _lastTimestamp - now;
                if (drift < MaximumClockDriftMilliseconds)
                {
                    SleepForClockDrift(drift);
                    now = CurrentTimeMilliseconds();
                    if (now < _lastTimestamp)
                    {
                        throw new ClockMovedBackwardsException(_lastTimestamp - now);
                    }
                }
                else
                {
                    throw new ClockMovedBackwardsException(drift);
                }
            }

            if (now == _lastTimestamp)
            {
                _sequence = (_sequence + 1) & MaximumSequence;
                if (_sequence == 0)
                {
                    now = SpinUntilNextMillisecond(_lastTimestamp);
                }
            }
            else
            {
                _sequence = 0;
            }

            EnsureLeaseActive();
            var timestamp = now - _customEpoch;
            if (timestamp < 0 || timestamp > (long.MaxValue >> TimestampShift))
            {
                throw new InvalidOperationException("Snowflake timestamp is outside the positive 64-bit ID range.");
            }

            _lastTimestamp = now;
            return (timestamp << TimestampShift) | (_workerId << WorkerIdShift) | _sequence;
        }
    }

    public long ExtractTimestamp(long id)
    {
        return (id >>> TimestampShift) + _customEpoch;
    }

    public long ExtractWorker(long id)
    {
        return (id >>> WorkerIdShift) & MaximumWorkerId;
    }

    public long ExtractSequence(long id)
    {
        return id & MaximumSequence;
    }

    private long SpinUntilNextMillisecond(long lastTimestamp)
    {
        var timestamp = CurrentTimeMilliseconds();
        while (timestamp <= lastTimestamp)
        {
            timestamp = CurrentTimeMilliseconds();
        }

        return timestamp;
    }

    private void SleepForClockDrift(long drift)
    {
        try
        {
            Thread.Sleep((int)drift);
        }
        catch (ThreadInterruptedException exception)
        {
            throw new InvalidOperationException("Error while fixing clock skew ", exception);
        }
    }

    private long CurrentTimeMilliseconds()
    {
        return _timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
    }

    private void EnsureLeaseActive()
    {
        if (!_workerIdLease.IsActive || _workerIdLease.WorkerId != _workerId)
        {
            throw new InvalidOperationException("The Snowflake worker-ID lease is no longer active.");
        }
    }

    public sealed class ClockMovedBackwardsException : InvalidOperationException
    {
        public ClockMovedBackwardsException(long drift)
            : base($"System Clock moved backwards for {drift} milliseconds. Cannot guarantee id uniqueness")
        {
            Drift = drift;
        }

        public long Drift { get; }
    }
}
