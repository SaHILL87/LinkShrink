using LinkShrink.Api.Middleware;
using LinkShrink.Application.Handlers.Commands;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Infrastructure.Configuration;
using LinkShrink.Infrastructure.IdGeneration;
using LinkShrink.Infrastructure.Persistence;
using LinkShrink.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace LinkShrink.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddLinkShrinkServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton(TimeProvider.System);

        services.AddOptions<SnowflakeOptions>()
            .Bind(configuration.GetSection(SnowflakeOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => options.WorkerId is >= 0 and <= 1023,
                "App:Snowflake:WorkerId must be configured between 0 and 1023.")
            .ValidateOnStart();

        services.AddOptions<UrlShortenerOptions>()
            .Bind(configuration.GetSection(UrlShortenerOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                IsValidPublicBaseUrl,
                "App:UrlShortener:PublicBaseUrl must be a valid absolute HTTP or HTTPS URI.")
            .ValidateOnStart();

        services.AddOptions<DevelopmentAuthOptions>()
            .Bind(configuration.GetSection(DevelopmentAuthOptions.SectionName));

        services.AddOptions<DatabaseOptions>()
            .Configure(options =>
            {
                options.ConnectionString = ResolvePostgresConnectionString(configuration);
            })
            .Validate(
                options => IsValidPostgresConnectionString(options.ConnectionString),
                "ConnectionStrings:PostgreSql (or ConnectionStrings:DefaultConnection) must be a valid PostgreSQL connection string with Host and Database.")
            .ValidateOnStart();

        services.AddSingleton<IUrlShortenerSettings, UrlShortenerSettings>();
        services.AddSingleton<IWorkerIdLease, StaticWorkerIdLease>();
        services.AddSingleton<IIdGenerator>(sp =>
        {
            var timeProvider = sp.GetRequiredService<TimeProvider>();
            var workerIdLease = sp.GetRequiredService<IWorkerIdLease>();
            var snowflakeOptions = sp.GetRequiredService<IOptions<SnowflakeOptions>>().Value;
            return new SnowflakeIdGenerator(timeProvider, workerIdLease, snowflakeOptions.CustomEpoch);
        });

        services.AddDbContext<LinkShrinkDbContext>((serviceProvider, options) =>
        {
            var connectionString = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString;
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(LinkShrinkDbContext).Assembly.FullName));
        });

        services.AddScoped<IShortUrlRepository, PostgresShortUrlRepository>();

        services.AddSingleton<ShortenUrlCommandValidator>();
        services.AddScoped<IShortenUrlCommandHandler, ShortenUrlCommandHandler>();

        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddControllers();
        services.AddOpenApi();
        services.AddHealthChecks();

        return services;
    }

    private static string ResolvePostgresConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString(DatabaseOptions.ConnectionStringName)
        ?? configuration.GetConnectionString(DatabaseOptions.FallbackConnectionStringName)
        ?? string.Empty;

    private static bool IsValidPostgresConnectionString(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return false;
        }

        try
        {
            var builder = new NpgsqlConnectionStringBuilder(connectionString);
            return !string.IsNullOrWhiteSpace(builder.Host)
                && !string.IsNullOrWhiteSpace(builder.Database);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsValidPublicBaseUrl(UrlShortenerOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.PublicBaseUrl))
        {
            return false;
        }

        if (!Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var scheme = uri.Scheme.ToLowerInvariant();
        if (scheme != Uri.UriSchemeHttp && scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        return !string.IsNullOrWhiteSpace(uri.Host)
            && uri.HostNameType is UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6;
    }
}
