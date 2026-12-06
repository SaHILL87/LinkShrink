namespace LinkShrink.Infrastructure.Configuration;

public sealed class DevelopmentAuthOptions
{
    public const string SectionName = "App:DevelopmentAuth";

    public bool Enabled { get; set; }

    public string DefaultUserId { get; set; } = "dev-user";

    public string HeaderName { get; set; } = "X-Dev-User-Id";
}
