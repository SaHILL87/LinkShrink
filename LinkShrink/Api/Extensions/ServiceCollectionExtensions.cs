using LinkShrink.Api.Middleware;
using LinkShrink.Application.Handlers.Commands;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Infrastructure.Configuration;
using LinkShrink.Infrastructure.IdGeneration;
using LinkShrink.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Options;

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

        services.AddSingleton<IUrlShortenerSettings, UrlShortenerSettings>();
        services.AddSingleton<IWorkerIdLease, StaticWorkerIdLease>();
        services.AddSingleton<IIdGenerator>(sp =>
        {
            var timeProvider = sp.GetRequiredService<TimeProvider>();
            var workerIdLease = sp.GetRequiredService<IWorkerIdLease>();
            var snowflakeOptions = sp.GetRequiredService<IOptions<SnowflakeOptions>>().Value;
            return new SnowflakeIdGenerator(timeProvider, workerIdLease, snowflakeOptions.CustomEpoch);
        });

        // Temporary dummy repository until PostgreSQL + EF Core persistence is wired.
        services.AddSingleton<IShortUrlRepository, DummyShortUrlRepository>();

        services.AddSingleton<ShortenUrlCommandValidator>();
        services.AddScoped<IShortenUrlCommandHandler, ShortenUrlCommandHandler>();

        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddControllers();
        services.AddOpenApi();
        services.AddHealthChecks();

        return services;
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
