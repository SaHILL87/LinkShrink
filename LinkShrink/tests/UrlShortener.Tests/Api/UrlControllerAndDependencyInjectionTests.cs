using LinkShrink.Api.Contracts.Requests;
using LinkShrink.Api.Contracts.Responses;
using LinkShrink.Api.Controllers.v1;
using LinkShrink.Api.Extensions;
using LinkShrink.Application.Handlers.Commands;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Infrastructure.Configuration;
using LinkShrink.Infrastructure.IdGeneration;
using LinkShrink.Infrastructure.Persistence.Repositories;
using LinkShrink.Tests.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LinkShrink.Tests.Api;

public sealed class UrlControllerAndDependencyInjectionTests
{
    [Fact]
    public async Task PostShortenUrl_WorksWithoutAuth_Returns201WithLocationAndSnowflakeCode_Then200Idempotently()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repository = new DummyShortUrlRepository(NullLogger<DummyShortUrlRepository>.Instance);
        var idGenerator = new SnowflakeIdGenerator(timeProvider, new TestLease(0));
        var settings = new UrlShortenerSettings(Options.Create(new UrlShortenerOptions
        {
            PublicBaseUrl = "http://localhost:5062"
        }));
        var handler = new ShortenUrlCommandHandler(
            repository,
            idGenerator,
            settings,
            new ShortenUrlCommandValidator(settings),
            timeProvider,
            NullLogger<ShortenUrlCommandHandler>.Instance);

        var controller = new UrlController(
            handler,
            Options.Create(new DevelopmentAuthOptions { Enabled = false }))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var createdAction = await controller.ShortenUrl(
            new ShortenUrlRequest("HTTPS://Example.COM:443/Path?a=1#frag", TtlSeconds: 600),
            CancellationToken.None);

        var createdResult = Assert.IsType<CreatedResult>(createdAction);
        Assert.Equal(StatusCodes.Status201Created, createdResult.StatusCode);
        var createdPayload = Assert.IsType<ShortenUrlResponse>(createdResult.Value);
        Assert.Equal(createdPayload.ShortUrl, createdResult.Location);
        Assert.True(createdPayload.Id > 0);
        Assert.False(string.IsNullOrWhiteSpace(createdPayload.ShortCode));
        Assert.Equal($"http://localhost:5062/{createdPayload.ShortCode}", createdPayload.ShortUrl);
        Assert.Equal("https://example.com/Path?a=1", createdPayload.LongUrl);

        var idempotentAction = await controller.ShortenUrl(
            new ShortenUrlRequest("https://example.com/Path?a=1"),
            CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(idempotentAction);
        Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        var okPayload = Assert.IsType<ShortenUrlResponse>(okResult.Value);
        Assert.Equal(createdPayload.Id, okPayload.Id);
        Assert.Equal(createdPayload.ShortCode, okPayload.ShortCode);
    }

    [Fact]
    public async Task PostShortenUrl_Returns400ValidationProblem_WhenUrlInvalid()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repository = new DummyShortUrlRepository(NullLogger<DummyShortUrlRepository>.Instance);
        var idGenerator = new SnowflakeIdGenerator(timeProvider, new TestLease(0));
        var settings = new UrlShortenerSettings(Options.Create(new UrlShortenerOptions
        {
            PublicBaseUrl = "http://localhost:5062"
        }));
        var handler = new ShortenUrlCommandHandler(
            repository,
            idGenerator,
            settings,
            new ShortenUrlCommandValidator(settings),
            timeProvider,
            NullLogger<ShortenUrlCommandHandler>.Instance);

        var controller = new UrlController(
            handler,
            Options.Create(new DevelopmentAuthOptions { Enabled = true }))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var actionResult = await controller.ShortenUrl(
            new ShortenUrlRequest("javascript:alert(1)"),
            CancellationToken.None);

        var objectResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        var details = Assert.IsType<ValidationProblemDetails>(objectResult.Value);
        Assert.True(details.Errors.ContainsKey("longUrl"));
    }

    [Fact]
    public void AddLinkShrinkServices_ValidatesRequiredConfigurationOnStart()
    {
        var validConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:Snowflake:CustomEpoch"] = "1735689600000",
                ["App:Snowflake:WorkerId"] = "0",
                ["App:UrlShortener:PublicBaseUrl"] = "http://localhost:5062"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinkShrinkServices(validConfig);

        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<IShortUrlRepository>());
        Assert.NotNull(provider.GetRequiredService<IIdGenerator>());
        Assert.NotNull(provider.GetRequiredService<IShortenUrlCommandHandler>());
    }

    [Fact]
    public void AddLinkShrinkServices_RejectsMissingPublicBaseUrl()
    {
        var invalidConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:Snowflake:CustomEpoch"] = "1735689600000",
                ["App:Snowflake:WorkerId"] = "0"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinkShrinkServices(invalidConfig);

        using var provider = services.BuildServiceProvider();
        var validator = provider.GetRequiredService<IValidateOptions<UrlShortenerOptions>>();
        var result = validator.Validate(Options.DefaultName, new UrlShortenerOptions());
        Assert.True(result.Failed);
    }

    private sealed class TestLease(long workerId) : IWorkerIdLease
    {
        public long WorkerId => workerId;
        public bool IsActive => true;
    }
}
