using System.Security.Claims;
using LinkShrink.Api.Contracts.Requests;
using LinkShrink.Api.Contracts.Responses;
using LinkShrink.Api.Controllers.v1;
using LinkShrink.Api.Extensions;
using LinkShrink.Application.Handlers.Commands.Implementations;
using LinkShrink.Application.Handlers.Commands.Interfaces;
using LinkShrink.Application.Handlers.Queries.Interfaces;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Infrastructure.Auth;
using LinkShrink.Infrastructure.Configuration;
using LinkShrink.Infrastructure.IdGeneration.Implementations;
using LinkShrink.Infrastructure.IdGeneration.Interfaces;
using LinkShrink.Infrastructure.Persistence;
using LinkShrink.Infrastructure.Persistence.Repositories;
using LinkShrink.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;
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
    private const string ValidSigningKey = "unit-test-signing-key-with-at-least-32-bytes";

    [Fact]
    public void UrlController_RequiresAuthorization()
    {
        var authorizeAttr = typeof(UrlController).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true);
        Assert.NotEmpty(authorizeAttr);
    }

    [Fact]
    public async Task PostShortenUrl_WithAuthenticatedUser_Returns201WithLocationAndSnowflakeCode_Then200Idempotently()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repository = new InMemoryShortUrlRepository(NullLogger<InMemoryShortUrlRepository>.Instance);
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

        var userId = Guid.Parse("3f1c9a52-7b1e-4c2a-9d0e-5a6f1b2c3d4e");
        var controller = new UrlController(handler)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateAuthenticatedHttpContext(ClaimTypes.NameIdentifier, userId.ToString("D"))
            }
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
    public async Task PostShortenUrl_SupportsSubClaimFallback_AndRejectsMissingOrInvalidIdentityWith401()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repository = new InMemoryShortUrlRepository(NullLogger<InMemoryShortUrlRepository>.Instance);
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

        var subOnlyController = new UrlController(handler)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateAuthenticatedHttpContext("sub", "3f1c9a52-7b1e-4c2a-9d0e-5a6f1b2c3d4e")
            }
        };

        var created = await subOnlyController.ShortenUrl(
            new ShortenUrlRequest("https://example.com/sub-claim"),
            CancellationToken.None);
        Assert.IsType<CreatedResult>(created);

        var unauthenticatedController = new UrlController(handler)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var unauthenticatedResult = await unauthenticatedController.ShortenUrl(
            new ShortenUrlRequest("https://example.com/no-auth"),
            CancellationToken.None);
        var unauthObj = Assert.IsType<ObjectResult>(unauthenticatedResult);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthObj.StatusCode);

        var invalidClaimController = new UrlController(handler)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateAuthenticatedHttpContext(ClaimTypes.NameIdentifier, "not-a-guid")
            }
        };
        var invalidClaimResult = await invalidClaimController.ShortenUrl(
            new ShortenUrlRequest("https://example.com/bad-claim"),
            CancellationToken.None);
        var invalidClaimObj = Assert.IsType<ObjectResult>(invalidClaimResult);
        Assert.Equal(StatusCodes.Status401Unauthorized, invalidClaimObj.StatusCode);
    }

    [Fact]
    public async Task PostShortenUrl_Returns400ValidationProblem_WhenUrlInvalid()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        var repository = new InMemoryShortUrlRepository(NullLogger<InMemoryShortUrlRepository>.Instance);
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

        var controller = new UrlController(handler)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateAuthenticatedHttpContext(
                    ClaimTypes.NameIdentifier,
                    "3f1c9a52-7b1e-4c2a-9d0e-5a6f1b2c3d4e")
            }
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
                ["App:UrlShortener:PublicBaseUrl"] = "http://localhost:5062",
                ["App:Jwt:Issuer"] = "LinkShrink",
                ["App:Jwt:Audience"] = "LinkShrink.Clients",
                ["App:Jwt:SigningKey"] = ValidSigningKey,
                ["App:Jwt:ExpiresInSeconds"] = "3600",
                ["ConnectionStrings:PostgreSql"] = "Host=localhost;Port=5432;Database=linkshrink;Username=postgres;Password=test"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinkShrinkServices(validConfig);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true
        });
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<LinkShrinkDbContext>());
        Assert.IsType<PostgresShortUrlRepository>(scope.ServiceProvider.GetRequiredService<IShortUrlRepository>());
        Assert.IsType<PostgresUserRepository>(scope.ServiceProvider.GetRequiredService<IUserRepository>());
        Assert.IsType<IdentityPasswordHasher>(scope.ServiceProvider.GetRequiredService<IPasswordHasher>());
        Assert.IsType<JwtTokenService>(scope.ServiceProvider.GetRequiredService<IJwtTokenService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IIdGenerator>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IRegisterUserCommandHandler>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ILoginCommandHandler>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IGetCurrentUserQueryHandler>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IShortenUrlCommandHandler>());
    }

    [Fact]
    public void AddLinkShrinkServices_SupportsDefaultConnectionFallback()
    {
        var validConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:Snowflake:CustomEpoch"] = "1735689600000",
                ["App:Snowflake:WorkerId"] = "0",
                ["App:UrlShortener:PublicBaseUrl"] = "http://localhost:5062",
                ["App:Jwt:Issuer"] = "LinkShrink",
                ["App:Jwt:Audience"] = "LinkShrink.Clients",
                ["App:Jwt:SigningKey"] = ValidSigningKey,
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Port=5432;Database=linkshrink;Username=postgres;Password=test"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinkShrinkServices(validConfig);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        Assert.Contains("Database=linkshrink", options.ConnectionString, StringComparison.Ordinal);
    }

    [Fact]
    public void AddLinkShrinkServices_RejectsMissingPublicBaseUrl()
    {
        var invalidConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:Snowflake:CustomEpoch"] = "1735689600000",
                ["App:Snowflake:WorkerId"] = "0",
                ["App:Jwt:Issuer"] = "LinkShrink",
                ["App:Jwt:Audience"] = "LinkShrink.Clients",
                ["App:Jwt:SigningKey"] = ValidSigningKey,
                ["ConnectionStrings:PostgreSql"] = "Host=localhost;Database=linkshrink;Username=postgres;Password=test"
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

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Host=localhost")]
    [InlineData("not-a-valid-connection-string")]
    public void AddLinkShrinkServices_RejectsMissingOrInvalidPostgresConnectionString(string? connectionString)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:Snowflake:CustomEpoch"] = "1735689600000",
                ["App:Snowflake:WorkerId"] = "0",
                ["App:UrlShortener:PublicBaseUrl"] = "http://localhost:5062",
                ["App:Jwt:Issuer"] = "LinkShrink",
                ["App:Jwt:Audience"] = "LinkShrink.Clients",
                ["App:Jwt:SigningKey"] = ValidSigningKey,
                ["ConnectionStrings:PostgreSql"] = connectionString
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinkShrinkServices(config);

        using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<DatabaseOptions>>().Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short-key-under-32-bytes")]
    public void AddLinkShrinkServices_RejectsMissingOrShortJwtSigningKey(string? signingKey)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:Snowflake:CustomEpoch"] = "1735689600000",
                ["App:Snowflake:WorkerId"] = "0",
                ["App:UrlShortener:PublicBaseUrl"] = "http://localhost:5062",
                ["App:Jwt:Issuer"] = "LinkShrink",
                ["App:Jwt:Audience"] = "LinkShrink.Clients",
                ["App:Jwt:SigningKey"] = signingKey,
                ["ConnectionStrings:PostgreSql"] = "Host=localhost;Database=linkshrink;Username=postgres;Password=test"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLinkShrinkServices(config);

        using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<JwtOptions>>().Value);
    }

    private static DefaultHttpContext CreateAuthenticatedHttpContext(string claimType, string claimValue)
    {
        var identity = new ClaimsIdentity([new Claim(claimType, claimValue)], "Bearer");
        return new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
    }

    private sealed class TestLease(long workerId) : IWorkerIdLease
    {
        public long WorkerId => workerId;
        public bool IsActive => true;
    }
}
