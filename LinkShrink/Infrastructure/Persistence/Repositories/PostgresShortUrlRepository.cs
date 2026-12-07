using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.Interfaces;
using LinkShrink.Domain.ValueObjects;
using LinkShrink.Infrastructure.Persistence.Configurations;
using LinkShrink.Infrastructure.Persistence.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LinkShrink.Infrastructure.Persistence.Repositories;

public sealed class PostgresShortUrlRepository : IShortUrlRepository
{
    private readonly LinkShrinkDbContext _dbContext;
    private readonly ILogger<PostgresShortUrlRepository> _logger;

    public PostgresShortUrlRepository(
        LinkShrinkDbContext dbContext,
        ILogger<PostgresShortUrlRepository> logger)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ShortUrl?> FindActiveByUserAndHashAsync(
        Guid userId,
        byte[] longUrlHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("Owner user ID is required.", nameof(userId));
        }

        ArgumentNullException.ThrowIfNull(longUrlHash);

        var utcNow = now.ToUniversalTime();

        var entity = await _dbContext.UrlMappings
            .AsNoTracking()
            .Where(x =>
                x.UserId == userId
                && x.LongUrlHash == longUrlHash
                && !x.IsDisabled
                && (x.ExpiresAt == null || x.ExpiresAt > utcNow))
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return entity?.ToDomain();
    }

    public async Task<ShortUrl?> FindByShortCodeAsync(
        ShortCode shortCode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(shortCode);

        var code = shortCode.Value;
        var entity = await _dbContext.UrlMappings
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.ShortCode == code, cancellationToken);

        return entity?.ToDomain();
    }

    public async Task<ShortUrlInsertResult> InsertReplacingExpiredAsync(
        ShortUrl shortUrl,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(shortUrl);

        var utcNow = now.ToUniversalTime();
        var hash = shortUrl.OriginalUrl.Hash;

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        await _dbContext.UrlMappings
            .Where(x =>
                x.UserId == shortUrl.UserId
                && x.LongUrlHash == hash
                && !x.IsDisabled
                && x.ExpiresAt != null
                && x.ExpiresAt <= utcNow)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.IsDisabled, true),
                cancellationToken);

        var entity = UrlMappingDto.FromDomain(shortUrl);
        _dbContext.UrlMappings.Add(entity);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            _dbContext.Entry(entity).State = EntityState.Detached;

            _logger.LogInformation(
                "Persisted ShortUrl {ShortUrlId} ({ShortCode}) for user {UserId}.",
                entity.Id,
                entity.ShortCode,
                entity.UserId);

            return ShortUrlInsertResult.Created(entity.ToDomain());
        }
        catch (DbUpdateException ex) when (TryGetUniqueConstraintName(ex, out var constraintName))
        {
            _dbContext.Entry(entity).State = EntityState.Detached;
            await transaction.RollbackAsync(cancellationToken);

            if (string.Equals(constraintName, UrlMappingDtoConfiguration.ShortCodeUniqueIndexName, StringComparison.Ordinal) ||
                string.Equals(constraintName, UrlMappingDtoConfiguration.PrimaryKeyName, StringComparison.Ordinal))
            {
                _logger.LogWarning(
                    "PostgreSQL unique constraint {ConstraintName} collision for ShortUrl {ShortUrlId} ({ShortCode}).",
                    constraintName,
                    shortUrl.Id,
                    shortUrl.ShortCode.Value);

                return ShortUrlInsertResult.ShortCodeCollision();
            }

            if (string.Equals(constraintName, UrlMappingDtoConfiguration.ActiveUserUrlHashUniqueIndexName, StringComparison.Ordinal))
            {
                var concurrentRow = await _dbContext.UrlMappings
                    .AsNoTracking()
                    .Where(x =>
                        x.UserId == shortUrl.UserId
                        && x.LongUrlHash == hash
                        && !x.IsDisabled)
                    .OrderByDescending(x => x.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (concurrentRow is null)
                {
                    return ShortUrlInsertResult.ExpiredDuplicateRace();
                }

                var winner = concurrentRow.ToDomain();
                return winner.IsActive(utcNow)
                    ? ShortUrlInsertResult.IdempotencyConflict(winner)
                    : ShortUrlInsertResult.ExpiredDuplicateRace();
            }

            throw;
        }
    }

    private static bool TryGetUniqueConstraintName(DbUpdateException exception, out string? constraintName)
    {
        if (exception.InnerException is PostgresException pgEx &&
            string.Equals(pgEx.SqlState, PostgresErrorCodes.UniqueViolation, StringComparison.Ordinal))
        {
            constraintName = pgEx.ConstraintName;
            return true;
        }

        constraintName = null;
        return false;
    }
}
