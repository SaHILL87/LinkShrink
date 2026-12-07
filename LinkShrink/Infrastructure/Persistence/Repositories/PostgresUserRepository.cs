using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Domain.ValueObjects;
using LinkShrink.Infrastructure.Persistence.Configurations;
using LinkShrink.Infrastructure.Persistence.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LinkShrink.Infrastructure.Persistence.Repositories;

public sealed class PostgresUserRepository : IUserRepository
{
    private readonly LinkShrinkDbContext _dbContext;
    private readonly ILogger<PostgresUserRepository> _logger;

    public PostgresUserRepository(
        LinkShrinkDbContext dbContext,
        ILogger<PostgresUserRepository> logger)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return null;
        }

        var dto = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        return dto?.ToDomain();
    }

    public async Task<User?> FindByEmailAsync(Email email, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);

        var normalizedEmail = email.Value;
        var dto = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Email == normalizedEmail, cancellationToken);

        return dto?.ToDomain();
    }

    public async Task<UserInsertResult> InsertAsync(User user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var dto = UserDto.FromDomain(user);
        _dbContext.Users.Add(dto);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            _dbContext.Entry(dto).State = EntityState.Detached;

            _logger.LogInformation("Persisted user {UserId}.", dto.Id);
            return UserInsertResult.Created(dto.ToDomain());
        }
        catch (DbUpdateException ex) when (IsDuplicateEmailViolation(ex))
        {
            _dbContext.Entry(dto).State = EntityState.Detached;
            _logger.LogInformation("Rejected duplicate user registration due to unique email constraint.");
            return UserInsertResult.DuplicateEmail();
        }
    }

    public async Task UpdatePasswordHashAsync(
        Guid userId,
        string passwordHash,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID must be a non-empty GUID.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        await _dbContext.Users
            .Where(x => x.Id == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.PasswordHash, passwordHash),
                cancellationToken);
    }

    private static bool IsDuplicateEmailViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException pgEx
        && string.Equals(pgEx.SqlState, PostgresErrorCodes.UniqueViolation, StringComparison.Ordinal)
        && string.Equals(pgEx.ConstraintName, UserDtoConfiguration.EmailUniqueIndexName, StringComparison.Ordinal);
}
