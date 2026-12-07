using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.ValueObjects;

namespace LinkShrink.Infrastructure.Persistence.DTO;

/// <summary>
/// Persistence DTO mapped to the <c>users</c> PostgreSQL table.
/// </summary>
public sealed class UserDto
{
    public Guid Id { get; set; }

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public static UserDto FromDomain(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email.Value,
            PasswordHash = user.PasswordHash,
            CreatedAt = user.CreatedAt.ToUniversalTime()
        };
    }

    public User ToDomain() =>
        User.Rehydrate(
            Id,
            Domain.ValueObjects.Email.Rehydrate(Email),
            PasswordHash,
            CreatedAt);
}
