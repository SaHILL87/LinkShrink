using LinkShrink.Application.Common;
using LinkShrink.Application.Handlers.Commands.Interfaces;
using LinkShrink.Application.Interfaces;
using LinkShrink.Application.Models;
using LinkShrink.Application.Validators;
using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace LinkShrink.Application.Handlers.Commands.Implementations;

public sealed class ShortenUrlCommandHandler : IShortenUrlCommandHandler
{
    public const int MaxCreationAttempts = 5;

    private readonly IShortUrlRepository _shortUrlRepository;
    private readonly IIdGenerator _idGenerator;
    private readonly IUrlShortenerSettings _settings;
    private readonly ShortenUrlCommandValidator _validator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ShortenUrlCommandHandler> _logger;

    public ShortenUrlCommandHandler(
        IShortUrlRepository shortUrlRepository,
        IIdGenerator idGenerator,
        IUrlShortenerSettings settings,
        ShortenUrlCommandValidator validator,
        TimeProvider timeProvider,
        ILogger<ShortenUrlCommandHandler> logger)
    {
        _shortUrlRepository = shortUrlRepository ?? throw new ArgumentNullException(nameof(shortUrlRepository));
        _idGenerator = idGenerator ?? throw new ArgumentNullException(nameof(idGenerator));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Result<ShortenUrlResult>> HandleAsync(
        ShortenUrlCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = _timeProvider.GetUtcNow();
        var validated = _validator.Validate(command, now, out var validationError);
        if (validated is null)
        {
            return Result<ShortenUrlResult>.Failure(validationError!);
        }

        var userId = command.UserId;
        var existing = await _shortUrlRepository.FindActiveByUserAndHashAsync(
            userId,
            validated.OriginalUrl.Hash,
            now,
            cancellationToken);

        if (existing is not null)
        {
            return Result<ShortenUrlResult>.Success(MapToResult(existing, isCreated: false));
        }

        for (var attempt = 1; attempt <= MaxCreationAttempts; attempt++)
        {
            long id;
            try
            {
                id = _idGenerator.NextId();
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogError(ex, "Snowflake ID generation failed on attempt {Attempt}.", attempt);
                return Result<ShortenUrlResult>.Failure(
                    AppError.ServiceUnavailable(
                        "id_generation_unavailable",
                        "Unable to generate a short link identifier right now. Please try again."));
            }

            var shortUrl = ShortUrl.Create(
                id,
                validated.OriginalUrl,
                userId,
                validated.Expiry,
                now);

            var insertResult = await _shortUrlRepository.InsertReplacingExpiredAsync(
                shortUrl,
                now,
                cancellationToken);

            switch (insertResult.Outcome)
            {
                case ShortUrlInsertOutcome.Created:
                    var createdAggregate = insertResult.ShortUrl!;
                    createdAggregate.ClearDomainEvents();
                    _logger.LogInformation(
                        "Created ShortUrl aggregate {ShortUrlId} with short code {ShortCode}.",
                        createdAggregate.Id,
                        createdAggregate.ShortCode.Value);
                    return Result<ShortenUrlResult>.Success(MapToResult(createdAggregate, isCreated: true));

                case ShortUrlInsertOutcome.IdempotencyConflict:
                    var winner = insertResult.ShortUrl;
                    if (winner is not null && winner.IsActive(now))
                    {
                        return Result<ShortenUrlResult>.Success(MapToResult(winner, isCreated: false));
                    }

                    break;

                case ShortUrlInsertOutcome.ShortCodeCollision:
                    _logger.LogWarning(
                        "Short code collision for {ShortCode} on attempt {Attempt} of {MaxAttempts}.",
                        shortUrl.ShortCode.Value,
                        attempt,
                        MaxCreationAttempts);
                    break;

                case ShortUrlInsertOutcome.ExpiredDuplicateRace:
                    _logger.LogDebug(
                        "Concurrent duplicate expired before read on attempt {Attempt} of {MaxAttempts}.",
                        attempt,
                        MaxCreationAttempts);
                    break;
            }
        }

        _logger.LogError(
            "Exhausted {MaxAttempts} attempts to create a short link without collisions.",
            MaxCreationAttempts);

        return Result<ShortenUrlResult>.Failure(
            AppError.ServiceUnavailable(
                "short_code_allocation_exhausted",
                "Unable to allocate a unique short code after multiple attempts. Please try again."));
    }

    private ShortenUrlResult MapToResult(ShortUrl shortUrl, bool isCreated)
    {
        var baseUrl = _settings.PublicBaseUrl.TrimEnd('/');
        var generatedShortUrl = $"{baseUrl}/{shortUrl.ShortCode.Value}";

        return new ShortenUrlResult(
            Id: shortUrl.Id,
            ShortCode: shortUrl.ShortCode.Value,
            ShortUrl: generatedShortUrl,
            LongUrl: shortUrl.OriginalUrl.Value,
            CreatedAt: shortUrl.CreatedAt,
            ExpiresAt: shortUrl.Expiry.ExpiresAt,
            IsCreated: isCreated);
    }
}
