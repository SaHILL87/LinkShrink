using LinkShrink.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace LinkShrink.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for EF Core CLI commands (<c>dotnet ef migrations</c> / <c>dotnet ef database update</c>).
/// </summary>
public sealed class LinkShrinkDbContextFactory : IDesignTimeDbContextFactory<LinkShrinkDbContext>
{
    private const string DesignTimeFallbackConnectionString =
        "Host=localhost;Port=5432;Database=linkshrink;Username=postgres;Password=postgres";

    public LinkShrinkDbContext CreateDbContext(string[] args)
    {
        var basePath = ResolveProjectBasePath();
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddJsonFile(Path.Combine("Api", "Confidential.json"), optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString =
            configuration.GetConnectionString(DatabaseOptions.ConnectionStringName)
            ?? configuration.GetConnectionString(DatabaseOptions.FallbackConnectionStringName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = DesignTimeFallbackConnectionString;
        }

        var optionsBuilder = new DbContextOptionsBuilder<LinkShrinkDbContext>();
        optionsBuilder.UseNpgsql(
            connectionString,
            npgsql => npgsql.MigrationsAssembly(typeof(LinkShrinkDbContext).Assembly.FullName));

        return new LinkShrinkDbContext(optionsBuilder.Options);
    }

    private static string ResolveProjectBasePath()
    {
        var current = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(current, "LinkShrink.csproj")))
        {
            return current;
        }

        var nested = Path.Combine(current, "LinkShrink");
        if (File.Exists(Path.Combine(nested, "LinkShrink.csproj")))
        {
            return nested;
        }

        return AppContext.BaseDirectory;
    }
}
