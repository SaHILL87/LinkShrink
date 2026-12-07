using LinkShrink.Application.Common;
using LinkShrink.Application.Handlers.Commands.Interfaces;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Models;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace LinkShrink.Application.Handlers.Commands.Implementations;

public sealed class LoginCommandHandler : ILoginCommandHandler
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";

    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly LoginCommandValidator _validator;
    private readonly ILogger<LoginCommandHandler> _logger;

    public LoginCommandHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        LoginCommandValidator validator,
        ILogger<LoginCommandHandler> logger)
    {
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _passwordHasher = passwordHasher ?? throw new ArgumentNullException(nameof(passwordHasher));
        _jwtTokenService = jwtTokenService ?? throw new ArgumentNullException(nameof(jwtTokenService));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Result<LoginResult>> HandleAsync(
        LoginCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validated = _validator.Validate(command, out var validationError);
        if (validated is null)
        {
            return Result<LoginResult>.Failure(validationError!);
        }

        var user = await _userRepository.FindByEmailAsync(validated.Email, cancellationToken);
        if (user is null)
        {
            return Result<LoginResult>.Failure(
                AppError.Unauthorized("invalid_credentials", InvalidCredentialsMessage));
        }

        var verification = _passwordHasher.VerifyPassword(user.Id, user.PasswordHash, validated.Password);
        if (verification == PasswordVerificationOutcome.Failed)
        {
            _logger.LogWarning("Failed login attempt for user {UserId}.", user.Id);
            return Result<LoginResult>.Failure(
                AppError.Unauthorized("invalid_credentials", InvalidCredentialsMessage));
        }

        if (verification == PasswordVerificationOutcome.SuccessRehashNeeded)
        {
            var upgradedHash = _passwordHasher.HashPassword(user.Id, validated.Password);
            await _userRepository.UpdatePasswordHashAsync(user.Id, upgradedHash, cancellationToken);
        }

        var token = _jwtTokenService.CreateAccessToken(user);
        return Result<LoginResult>.Success(
            new LoginResult(token.AccessToken, token.TokenType, token.ExpiresInSeconds));
    }
}
