using LinkShrink.Infrastructure.Configuration;
using LinkShrink.Infrastructure.IdGeneration.Interfaces;
using Microsoft.Extensions.Options;

namespace LinkShrink.Infrastructure.IdGeneration.Implementations;

/// <summary>
/// Temporary development/single-node worker-ID lease backed by configuration.
/// Multi-replica production requires a distributed PostgreSQL or Redis lease provider.
/// </summary>
public sealed class StaticWorkerIdLease : IWorkerIdLease
{
    public StaticWorkerIdLease(IOptions<SnowflakeOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.Value.WorkerId.HasValue)
        {
            throw new InvalidOperationException(
                "App:Snowflake:WorkerId must be configured when using StaticWorkerIdLease.");
        }

        WorkerId = options.Value.WorkerId.Value;
    }

    public long WorkerId { get; }

    public bool IsActive => true;
}
