using System.Security.Cryptography;
using System.Text;

namespace LinkShrink.Domain.Services;

public static class UrlNormalizer
{
    public const int MaxUrlLength = 2048;

    public static UrlNormalizationResult NormalizeAndHash(
        string? rawUrl,
        string? publicBaseHost = null,
        IEnumerable<string>? blockedHosts = null)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return UrlNormalizationResult.Failure("Destination URL is required.");
        }

        if (rawUrl.Length > MaxUrlLength)
        {
            return UrlNormalizationResult.Failure($"Destination URL must not exceed {MaxUrlLength} characters.");
        }

        if (rawUrl.Length != rawUrl.Trim().Length)
        {
            return UrlNormalizationResult.Failure("Destination URL must not contain leading or trailing whitespace.");
        }

        foreach (var ch in rawUrl)
        {
            if (char.IsControl(ch))
            {
                return UrlNormalizationResult.Failure("Destination URL contains invalid control characters.");
            }
        }

        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri))
        {
            return UrlNormalizationResult.Failure("Destination URL must be a valid absolute HTTP or HTTPS URI.");
        }

        var scheme = uri.Scheme.ToLowerInvariant();
        if (scheme != Uri.UriSchemeHttp && scheme != Uri.UriSchemeHttps)
        {
            return UrlNormalizationResult.Failure("Destination URL must use the http or https scheme.");
        }

        if (string.IsNullOrWhiteSpace(uri.Host) ||
            uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6))
        {
            return UrlNormalizationResult.Failure("Destination URL must contain a valid host.");
        }

        if (IsDisallowedHost(uri, publicBaseHost, blockedHosts))
        {
            return UrlNormalizationResult.Failure("Destination URL host is not allowed.");
        }

        var host = uri.HostNameType == UriHostNameType.IPv6
            ? uri.Host.ToLowerInvariant()
            : uri.IdnHost.ToLowerInvariant();
        var userInfo = string.IsNullOrEmpty(uri.UserInfo) ? string.Empty : $"{uri.UserInfo}@";
        var port = uri.IsDefaultPort ? string.Empty : $":{uri.Port}";
        var pathAndQuery = uri.PathAndQuery;

        var normalized = $"{scheme}://{userInfo}{host}{port}{pathAndQuery}";
        if (normalized.Length > MaxUrlLength)
        {
            return UrlNormalizationResult.Failure($"Normalized destination URL must not exceed {MaxUrlLength} characters.");
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return UrlNormalizationResult.Success(normalized, hash);
    }

    private static bool IsDisallowedHost(
        Uri uri,
        string? publicBaseHost,
        IEnumerable<string>? blockedHosts)
    {
        if (MatchesHost(uri, publicBaseHost))
        {
            return true;
        }

        if (blockedHosts is null)
        {
            return false;
        }

        foreach (var blockedHost in blockedHosts)
        {
            if (MatchesHost(uri, blockedHost))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesHost(Uri uri, string? candidateHost)
    {
        if (string.IsNullOrWhiteSpace(candidateHost))
        {
            return false;
        }

        var trimmed = candidateHost.Trim();
        return string.Equals(uri.Host, trimmed, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.IdnHost, trimmed, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed record UrlNormalizationResult
{
    private UrlNormalizationResult(bool isSuccess, string? normalizedUrl, byte[]? hash, string? errorMessage)
    {
        IsSuccess = isSuccess;
        NormalizedUrl = normalizedUrl;
        Hash = hash;
        ErrorMessage = errorMessage;
    }

    public bool IsSuccess { get; }

    public string? NormalizedUrl { get; }

    public byte[]? Hash { get; }

    public string? ErrorMessage { get; }

    public static UrlNormalizationResult Success(string normalizedUrl, byte[] hash) =>
        new(true, normalizedUrl, hash, null);

    public static UrlNormalizationResult Failure(string errorMessage) =>
        new(false, null, null, errorMessage);
}
