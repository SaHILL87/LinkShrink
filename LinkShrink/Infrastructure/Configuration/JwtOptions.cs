using System.ComponentModel.DataAnnotations;
using System.Text;

namespace LinkShrink.Infrastructure.Configuration;

public sealed class JwtOptions
{
    public const string SectionName = "App:Jwt";
    public const int MinSigningKeyBytes = 32;

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    [Required]
    public string SigningKey { get; set; } = string.Empty;

    [Range(60, 86_400)]
    public int ExpiresInSeconds { get; set; } = 3600;

    public bool HasValidSigningKey() =>
        !string.IsNullOrWhiteSpace(SigningKey)
        && Encoding.UTF8.GetByteCount(SigningKey) >= MinSigningKeyBytes;
}
