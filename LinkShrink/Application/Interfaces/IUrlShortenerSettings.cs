namespace LinkShrink.Application.Interfaces;

public interface IUrlShortenerSettings
{
    string PublicBaseUrl { get; }

    string PublicBaseHost { get; }

    IReadOnlyCollection<string> BlockedHosts { get; }
}
