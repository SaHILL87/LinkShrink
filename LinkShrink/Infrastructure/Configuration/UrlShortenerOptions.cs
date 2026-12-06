using System.ComponentModel.DataAnnotations;

namespace LinkShrink.Infrastructure.Configuration;

public sealed class UrlShortenerOptions
{
    public const string SectionName = "App:UrlShortener";

    [Required]
    public string PublicBaseUrl { get; set; } = string.Empty;

    public string[] BlockedHosts { get; set; } = [];
}
