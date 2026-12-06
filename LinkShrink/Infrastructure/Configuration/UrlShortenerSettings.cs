using LinkShrink.Application.Interfaces;
using Microsoft.Extensions.Options;

namespace LinkShrink.Infrastructure.Configuration;

public sealed class UrlShortenerSettings : IUrlShortenerSettings
{
    public UrlShortenerSettings(IOptions<UrlShortenerOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var value = options.Value;

        if (!Uri.TryCreate(value.PublicBaseUrl, UriKind.Absolute, out var publicUri))
        {
            throw new InvalidOperationException("App:UrlShortener:PublicBaseUrl must be a valid absolute HTTP/HTTPS URI.");
        }

        PublicBaseUrl = value.PublicBaseUrl.TrimEnd('/');
        PublicBaseHost = publicUri.HostNameType == UriHostNameType.IPv6
            ? publicUri.Host
            : publicUri.IdnHost;
        BlockedHosts = value.BlockedHosts ?? [];
    }

    public string PublicBaseUrl { get; }

    public string PublicBaseHost { get; }

    public IReadOnlyCollection<string> BlockedHosts { get; }
}
