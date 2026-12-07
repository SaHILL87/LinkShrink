namespace LinkShrink.Application.Models;

public sealed record LoginResult(string AccessToken, string TokenType, int ExpiresInSeconds);
