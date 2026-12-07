using System.Text;
using LinkShrink.Application.Common;
using LinkShrink.Application.Handlers.Commands.Implementations;
using LinkShrink.Application.Handlers.Commands.Interfaces;
using LinkShrink.Application.Handlers.Queries.Implementations;
using LinkShrink.Application.Handlers.Queries.Interfaces;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Models;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Domain.ValueObjects;
using LinkShrink.Infrastructure.Auth;
using LinkShrink.Infrastructure.Configuration;
using LinkShrink.Tests.Helpers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace LinkShrink.Tests.Application;

public sealed class AuthHandlersTests
{
    private static readonly JwtOptions TestJwtOptions = new()
    {
        Issuer = "LinkShrink",
        Audience = "LinkShrink.Clients",
        SigningKey = "super-secret-signing-key-that-is-32-bytes-long",
        ExpiresInSeconds = 3600
    };

    [Fact]
    public async Task RegisterUser_HashesPasswordNormalizesEmailAndRejectsDuplicates()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        var repo = new InMemoryUserRepository();
        var hasher = new IdentityPasswordHasher();
        var handler = new RegisterUserCommandHandler(
            repo,
            hasher,
            new RegisterUserCommandValidator(),
            timeProvider,
            NullLogger<RegisterUserCommandHandler>.Instance);

        var created = await handler.HandleAsync(new RegisterUserCommand("  Asha@Example.COM ", "StrongPass123!"));

        Assert.True(created.IsSuccess);
        Assert.NotEqual(Guid.Empty, created.Value!.Id);
        Assert.Equal("asha@example.com", created.Value.Email);

        var persisted = await repo.FindByIdAsync(created.Value.Id);
        Assert.NotNull(persisted);
        Assert.NotEqual("StrongPass123!", persisted!.PasswordHash);
        Assert.Equal(
            PasswordVerificationOutcome.Success,
            hasher.VerifyPassword(persisted.Id, persisted.PasswordHash, "StrongPass123!"));

        var duplicate = await handler.HandleAsync(new RegisterUserCommand("asha@example.com", "AnotherPass123!"));
        Assert.False(duplicate.IsSuccess);
        Assert.Equal(ErrorType.Conflict, duplicate.Error!.Type);
    }

    [Fact]
    public async Task RegisterUser_Returns409Conflict_OnConcurrentDuplicateInsertRace()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        var repo = new DuplicateInsertRaceUserRepository();
        var handler = new RegisterUserCommandHandler(
            repo,
            new IdentityPasswordHasher(),
            new RegisterUserCommandValidator(),
            timeProvider,
            NullLogger<RegisterUserCommandHandler>.Instance);

        var result = await handler.HandleAsync(new RegisterUserCommand("race@example.com", "StrongPass123!"));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Conflict, result.Error!.Type);
    }

    [Theory]
    [InlineData("", "StrongPass123!", "email")]
    [InlineData("invalid-email", "StrongPass123!", "email")]
    [InlineData("asha@example.com", "short", "password")]
    [InlineData("asha@example.com", "       ", "password")]
    public async Task RegisterUser_ReturnsValidationError_ForInvalidInput(
        string email,
        string password,
        string expectedErrorKey)
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        var handler = new RegisterUserCommandHandler(
            new InMemoryUserRepository(),
            new IdentityPasswordHasher(),
            new RegisterUserCommandValidator(),
            timeProvider,
            NullLogger<RegisterUserCommandHandler>.Instance);

        var result = await handler.HandleAsync(new RegisterUserCommand(email, password));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.Validation, result.Error!.Type);
        Assert.True(result.Error.FieldErrors!.ContainsKey(expectedErrorKey));
    }

    [Fact]
    public async Task Login_IssuesValidHs256Jwt_AndReturnsGeneric401ForUnknownEmailOrWrongPassword()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        var repo = new InMemoryUserRepository();
        var hasher = new IdentityPasswordHasher();
        var jwtService = new JwtTokenService(Options.Create(TestJwtOptions), timeProvider);

        var registerHandler = new RegisterUserCommandHandler(
            repo,
            hasher,
            new RegisterUserCommandValidator(),
            timeProvider,
            NullLogger<RegisterUserCommandHandler>.Instance);
        var loginHandler = new LoginCommandHandler(
            repo,
            hasher,
            jwtService,
            new LoginCommandValidator(),
            NullLogger<LoginCommandHandler>.Instance);

        var registered = await registerHandler.HandleAsync(
            new RegisterUserCommand("asha@example.com", "StrongPass123!"));
        Assert.True(registered.IsSuccess);

        var loginResult = await loginHandler.HandleAsync(
            new LoginCommand("ASHA@EXAMPLE.COM", "StrongPass123!"));

        Assert.True(loginResult.IsSuccess);
        Assert.Equal("Bearer", loginResult.Value!.TokenType);
        Assert.Equal(3600, loginResult.Value.ExpiresInSeconds);

        var tokenHandler = new JsonWebTokenHandler();
        var validation = await tokenHandler.ValidateTokenAsync(
            loginResult.Value.AccessToken,
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = TestJwtOptions.Issuer,
                ValidateAudience = true,
                ValidAudience = TestJwtOptions.Audience,
                ValidateLifetime = true,
                LifetimeValidator = (_, expires, _, _) => expires > timeProvider.GetUtcNow().UtcDateTime,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtOptions.SigningKey))
            });

        Assert.True(validation.IsValid);
        Assert.Equal(registered.Value!.Id.ToString("D"), validation.Claims[JwtRegisteredClaimNames.Sub]?.ToString());
        Assert.Equal("asha@example.com", validation.Claims[JwtRegisteredClaimNames.Email]?.ToString());

        var unknownEmail = await loginHandler.HandleAsync(
            new LoginCommand("nobody@example.com", "StrongPass123!"));
        var wrongPassword = await loginHandler.HandleAsync(
            new LoginCommand("asha@example.com", "WrongPassword123!"));

        Assert.False(unknownEmail.IsSuccess);
        Assert.False(wrongPassword.IsSuccess);
        Assert.Equal(ErrorType.Unauthorized, unknownEmail.Error!.Type);
        Assert.Equal(ErrorType.Unauthorized, wrongPassword.Error!.Type);
        Assert.Equal(unknownEmail.Error.Code, wrongPassword.Error.Code);
        Assert.Equal(unknownEmail.Error.Message, wrongPassword.Error.Message);
    }

    [Fact]
    public async Task Login_RehashesPasswordWhenVerifierRequestsRehash()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        var repo = new InMemoryUserRepository();
        var userId = Guid.Parse("3f1c9a52-7b1e-4c2a-9d0e-5a6f1b2c3d4e");
        await repo.InsertAsync(User.Create(userId, Email.Create("rehash@example.com"), "legacy-hash", timeProvider.GetUtcNow()));

        var hasher = new RehashStubHasher();
        var jwtService = new JwtTokenService(Options.Create(TestJwtOptions), timeProvider);
        var loginHandler = new LoginCommandHandler(
            repo,
            hasher,
            jwtService,
            new LoginCommandValidator(),
            NullLogger<LoginCommandHandler>.Instance);

        var result = await loginHandler.HandleAsync(new LoginCommand("rehash@example.com", "StrongPass123!"));

        Assert.True(result.IsSuccess);
        var updated = await repo.FindByIdAsync(userId);
        Assert.Equal("upgraded-hash", updated!.PasswordHash);
    }

    [Fact]
    public async Task GetCurrentUser_ReturnsUserOrUnauthorized()
    {
        var timeProvider = new TestTimeProvider(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        var repo = new InMemoryUserRepository();
        var userId = Guid.Parse("3f1c9a52-7b1e-4c2a-9d0e-5a6f1b2c3d4e");
        await repo.InsertAsync(User.Create(userId, Email.Create("asha@example.com"), "hash", timeProvider.GetUtcNow()));

        var handler = new GetCurrentUserQueryHandler(repo);

        var found = await handler.HandleAsync(new GetCurrentUserQuery(userId));
        Assert.True(found.IsSuccess);
        Assert.Equal(userId, found.Value!.Id);
        Assert.Equal("asha@example.com", found.Value.Email);

        var emptyGuid = await handler.HandleAsync(new GetCurrentUserQuery(Guid.Empty));
        Assert.False(emptyGuid.IsSuccess);
        Assert.Equal(ErrorType.Unauthorized, emptyGuid.Error!.Type);

        var missing = await handler.HandleAsync(new GetCurrentUserQuery(Guid.NewGuid()));
        Assert.False(missing.IsSuccess);
        Assert.Equal(ErrorType.Unauthorized, missing.Error!.Type);
    }

    private sealed class RehashStubHasher : IPasswordHasher
    {
        public string HashPassword(Guid userId, string password) => "upgraded-hash";

        public PasswordVerificationOutcome VerifyPassword(Guid userId, string passwordHash, string providedPassword) =>
            PasswordVerificationOutcome.SuccessRehashNeeded;
    }

    private sealed class DuplicateInsertRaceUserRepository : IUserRepository
    {
        public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(null);

        public Task<User?> FindByEmailAsync(Email email, CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(null);

        public Task<UserInsertResult> InsertAsync(User user, CancellationToken cancellationToken = default) =>
            Task.FromResult(UserInsertResult.DuplicateEmail());

        public Task UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryUserRepository : IUserRepository
    {
        private readonly Dictionary<Guid, User> _byId = new();
        private readonly Dictionary<string, User> _byEmail = new(StringComparer.Ordinal);

        public Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_byId.TryGetValue(id, out var user) ? Clone(user) : null);

        public Task<User?> FindByEmailAsync(Email email, CancellationToken cancellationToken = default) =>
            Task.FromResult(_byEmail.TryGetValue(email.Value, out var user) ? Clone(user) : null);

        public Task<UserInsertResult> InsertAsync(User user, CancellationToken cancellationToken = default)
        {
            if (_byEmail.ContainsKey(user.Email.Value))
            {
                return Task.FromResult(UserInsertResult.DuplicateEmail());
            }

            var stored = Clone(user);
            _byId[stored.Id] = stored;
            _byEmail[stored.Email.Value] = stored;
            return Task.FromResult(UserInsertResult.Created(Clone(stored)));
        }

        public Task UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken cancellationToken = default)
        {
            if (_byId.TryGetValue(userId, out var user))
            {
                user.UpdatePasswordHash(passwordHash);
            }

            return Task.CompletedTask;
        }

        private static User Clone(User user) =>
            User.Rehydrate(user.Id, Email.Rehydrate(user.Email.Value), user.PasswordHash, user.CreatedAt);
    }
}
