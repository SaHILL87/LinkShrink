using System.Security.Claims;
using LinkShrink.Api.Contracts.Requests;
using LinkShrink.Api.Contracts.Responses;
using LinkShrink.Api.Controllers.v1;
using LinkShrink.Application.Handlers.Commands.Implementations;
using LinkShrink.Application.Handlers.Commands.Interfaces;
using LinkShrink.Application.Handlers.Queries.Implementations;
using LinkShrink.Application.Handlers.Queries.Interfaces;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Domain.ValueObjects;
using LinkShrink.Infrastructure.Auth;
using LinkShrink.Infrastructure.Configuration;
using LinkShrink.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LinkShrink.Tests.Api;

public sealed class AuthControllerTests
{
    private static readonly JwtOptions TestJwtOptions = new()
    {
        Issuer = "LinkShrink",
        Audience = "LinkShrink.Clients",
        SigningKey = "super-secret-signing-key-that-is-32-bytes-long",
        ExpiresInSeconds = 3600
    };

    [Fact]
    public void AuthController_HasAllowAnonymousOnRegisterAndLogin_AndAuthorizeOnMe()
    {
        var registerMethod = typeof(AuthController).GetMethod(nameof(AuthController.Register))!;
        var loginMethod = typeof(AuthController).GetMethod(nameof(AuthController.Login))!;
        var meMethod = typeof(AuthController).GetMethod(nameof(AuthController.Me))!;

        Assert.NotEmpty(registerMethod.GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true));
        Assert.NotEmpty(loginMethod.GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true));
        Assert.NotEmpty(meMethod.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true));
    }

    [Fact]
    public async Task RegisterLoginAndMe_RoundTripReturnsExpectedStatusCodesAndPayloads()
    {
        var controller = CreateController(out _);

        var registerAction = await controller.Register(
            new RegisterRequest("Asha@Example.com", "StrongPass123!"),
            CancellationToken.None);

        var created = Assert.IsType<CreatedResult>(registerAction);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var createdUser = Assert.IsType<AuthUserResponse>(created.Value);
        Assert.Equal("asha@example.com", createdUser.Email);

        var duplicateAction = await controller.Register(
            new RegisterRequest("asha@example.com", "StrongPass123!"),
            CancellationToken.None);

        var conflict = Assert.IsType<ObjectResult>(duplicateAction);
        Assert.Equal(StatusCodes.Status409Conflict, conflict.StatusCode);

        var loginAction = await controller.Login(
            new LoginRequest("asha@example.com", "StrongPass123!"),
            CancellationToken.None);

        var okLogin = Assert.IsType<OkObjectResult>(loginAction);
        var loginPayload = Assert.IsType<LoginResponse>(okLogin.Value);
        Assert.Equal("Bearer", loginPayload.TokenType);
        Assert.Equal(3600, loginPayload.ExpiresIn);
        Assert.False(string.IsNullOrWhiteSpace(loginPayload.AccessToken));

        var badLoginAction = await controller.Login(
            new LoginRequest("asha@example.com", "WrongPass123!"),
            CancellationToken.None);
        var unauthorized = Assert.IsType<ObjectResult>(badLoginAction);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthorized.StatusCode);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("sub", createdUser.Id.ToString("D"))],
                    "Bearer"))
            }
        };

        var meAction = await controller.Me(CancellationToken.None);
        var okMe = Assert.IsType<OkObjectResult>(meAction);
        var mePayload = Assert.IsType<AuthUserResponse>(okMe.Value);
        Assert.Equal(createdUser.Id, mePayload.Id);
        Assert.Equal("asha@example.com", mePayload.Email);
    }

    [Fact]
    public async Task Me_Returns401_WhenUnauthenticatedOrMissingSub()
    {
        var controller = CreateController(out _);
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var unauthResult = await controller.Me(CancellationToken.None);
        var unauthObj = Assert.IsType<ObjectResult>(unauthResult);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthObj.StatusCode);
    }

    private static AuthController CreateController(out StubUserRepository userRepository)
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        userRepository = new StubUserRepository();
        var hasher = new IdentityPasswordHasher();
        var jwtService = new JwtTokenService(Options.Create(TestJwtOptions), timeProvider);

        return new AuthController(
            new RegisterUserCommandHandler(
                userRepository,
                hasher,
                new RegisterUserCommandValidator(),
                timeProvider,
                NullLogger<RegisterUserCommandHandler>.Instance),
            new LoginCommandHandler(
                userRepository,
                hasher,
                jwtService,
                new LoginCommandValidator(),
                NullLogger<LoginCommandHandler>.Instance),
            new GetCurrentUserQueryHandler(userRepository))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    private sealed class StubUserRepository : IUserRepository
    {
        private readonly Dictionary<Guid, User> _byId = new();
        private readonly Dictionary<string, User> _byEmail = new(StringComparer.Ordinal);

        public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_byId.TryGetValue(id, out var user) ? user : null);

        public Task<User?> FindByEmailAsync(Email email, CancellationToken cancellationToken = default) =>
            Task.FromResult(_byEmail.TryGetValue(email.Value, out var user) ? user : null);

        public Task<UserInsertResult> InsertAsync(User user, CancellationToken cancellationToken = default)
        {
            if (_byEmail.ContainsKey(user.Email.Value))
            {
                return Task.FromResult(UserInsertResult.DuplicateEmail());
            }

            _byId[user.Id] = user;
            _byEmail[user.Email.Value] = user;
            return Task.FromResult(UserInsertResult.Created(user));
        }

        public Task UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
