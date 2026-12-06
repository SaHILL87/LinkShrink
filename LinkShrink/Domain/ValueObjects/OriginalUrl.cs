using LinkShrink.Domain.Services;

namespace LinkShrink.Domain.ValueObjects;

public sealed class OriginalUrl : IEquatable<OriginalUrl>
{
    private readonly byte[] _hash;

    private OriginalUrl(string value, byte[] hash)
    {
        Value = value;
        _hash = hash;
    }

    public string Value { get; }

    public byte[] Hash => [.. _hash];

    public ReadOnlySpan<byte> HashSpan => _hash;

    public static OriginalUrl Create(
        string rawUrl,
        string? publicBaseHost = null,
        IEnumerable<string>? blockedHosts = null)
    {
        if (!TryCreate(rawUrl, publicBaseHost, blockedHosts, out var originalUrl, out var errorMessage))
        {
            throw new ArgumentException(errorMessage, nameof(rawUrl));
        }

        return originalUrl!;
    }

    public static bool TryCreate(
        string? rawUrl,
        string? publicBaseHost,
        IEnumerable<string>? blockedHosts,
        out OriginalUrl? originalUrl,
        out string? errorMessage)
    {
        var result = UrlNormalizer.NormalizeAndHash(rawUrl, publicBaseHost, blockedHosts);
        if (!result.IsSuccess)
        {
            originalUrl = null;
            errorMessage = result.ErrorMessage;
            return false;
        }

        originalUrl = new OriginalUrl(result.NormalizedUrl!, result.Hash!);
        errorMessage = null;
        return true;
    }

    public static OriginalUrl Rehydrate(string normalizedUrl, byte[] hash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedUrl);
        ArgumentNullException.ThrowIfNull(hash);
        if (hash.Length != 32)
        {
            throw new ArgumentException("SHA-256 URL hash must be exactly 32 bytes.", nameof(hash));
        }

        return new OriginalUrl(normalizedUrl, [.. hash]);
    }

    public bool Equals(OriginalUrl? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as OriginalUrl);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
