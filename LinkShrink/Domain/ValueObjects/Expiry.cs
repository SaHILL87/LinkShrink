namespace LinkShrink.Domain.ValueObjects;

public sealed record Expiry
{
    public const long MinTtlSeconds = 60;
    public const long MaxTtlSeconds = 31_536_000;

    public static readonly Expiry None = new((DateTimeOffset?)null);

    private Expiry(DateTimeOffset? expiresAt)
    {
        ExpiresAt = expiresAt?.ToUniversalTime();
    }

    public DateTimeOffset? ExpiresAt { get; }

    public static bool TryFromTtlSeconds(
        long ttlSeconds,
        DateTimeOffset now,
        out Expiry? expiry,
        out string? errorMessage)
    {
        if (ttlSeconds < MinTtlSeconds || ttlSeconds > MaxTtlSeconds)
        {
            expiry = null;
            errorMessage = $"ttlSeconds must be between {MinTtlSeconds} and {MaxTtlSeconds} seconds.";
            return false;
        }

        expiry = new Expiry(now.ToUniversalTime().AddSeconds(ttlSeconds));
        errorMessage = null;
        return true;
    }

    public static bool TryFromExpiresAt(
        DateTimeOffset expiresAt,
        DateTimeOffset now,
        out Expiry? expiry,
        out string? errorMessage)
    {
        var utcExpiresAt = expiresAt.ToUniversalTime();
        var utcNow = now.ToUniversalTime();

        if (utcExpiresAt <= utcNow)
        {
            expiry = null;
            errorMessage = "expiresAt must be in the future.";
            return false;
        }

        expiry = new Expiry(utcExpiresAt);
        errorMessage = null;
        return true;
    }

    public static Expiry Rehydrate(DateTimeOffset? expiresAt) =>
        expiresAt.HasValue ? new Expiry(expiresAt.Value) : None;

    public bool IsExpired(DateTimeOffset now) =>
        ExpiresAt.HasValue && ExpiresAt.Value <= now.ToUniversalTime();
}
