using System.ComponentModel.DataAnnotations;
using LinkShrink.Infrastructure.IdGeneration.Implementations;

namespace LinkShrink.Infrastructure.Configuration;

public sealed class SnowflakeOptions
{
    public const string SectionName = "App:Snowflake";

    [Range(1, long.MaxValue)]
    public long CustomEpoch { get; set; } = SnowflakeIdGenerator.DefaultCustomEpoch;

    [Range(0, 1023)]
    public long? WorkerId { get; set; }
}
