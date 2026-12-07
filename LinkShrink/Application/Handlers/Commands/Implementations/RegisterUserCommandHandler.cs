using LinkShrink.Application.Common;
using LinkShrink.Application.Handlers.Commands.Interfaces;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Models;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace LinkShrink.Application.Handlers.Commands.Implementations;

public sealed class RegisterUserCommandHandler : IRegisterUserCommandHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly RegisterUserCommandValidator _validator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<RegisterUserCommandHandler> _logger;

    public RegisterUserCommandHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        RegisterUserCommandValidator validator,
        TimeProvider timeProvider,
        ILogger<RegisterUserCommandHandler> logger)
    {
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _passwordHasher = passwordHasher ?? throw new ArgumentNullException(nameof(passwordHasher));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Result<RegisterUserResult>> HandleAsync(
        RegisterUserCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validated = _validator.Validate(command, out var validationError);
        if (validated is null)
        {
            return Result<RegisterUserResult>.Failure(validationError!);
        }

        var existing = await _userRepository.FindByEmailAsync(validated.Email, cancellationToken);
        if (existing is not null)
        {
            return Result<RegisterUserResult>.Failure(
                AppError.Conflict(
                    "email_already_registered",
                    "An account with this email already exists."));
        }

        var now = _timeProvider.GetUtcNow();
        var userId = Guid.NewGuid();
        var passwordHash = _passwordHasher.HashPassword(userId, validated.Password);
        var user = User.Create(userId, validated.Email, passwordHash, now);

        var insertResult = await _userRepository.InsertAsync(user, cancellationToken);
        if (insertResult.Outcome == UserInsertOutcome.DuplicateEmail)
        {
            return Result<RegisterUserResult>.Failure(
                AppError.Conflict(
                    "email_already_registered",
                    "An account with this email already exists."));
        }

        var createdUser = insertResult.User!;
        createdUser.ClearDomainEvents();

        _logger.LogInformation("Registered new user account {UserId}.", createdUser.Id);
        return Result<RegisterUserResult>.Success(
            new RegisterUserResult(createdUser.Id, createdUser.Email.Value));
    }
}
