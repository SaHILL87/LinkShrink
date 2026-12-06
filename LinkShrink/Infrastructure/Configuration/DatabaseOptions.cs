namespace LinkShrink.Infrastructure.Configuration;

public sealed class DatabaseOptions
{
    public const string ConnectionStringName = "PostgreSql";
    public const string FallbackConnectionStringName = "DefaultConnection";

    public string ConnectionString { get; set; } = string.Empty;
}
