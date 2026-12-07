using LinkShrink.Domain.Aggregates;

namespace LinkShrink.Application.Interfaces;

public sealed record AccessTokenResult(
    string AccessToken,
    string TokenType,
    int ExpiresInSeconds);

public interface IJwtTokenService
{
    AccessTokenResult CreateAccessToken(User user);
}
