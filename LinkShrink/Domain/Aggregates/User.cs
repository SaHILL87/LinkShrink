using LinkShrink.Domain.Common;
using LinkShrink.Domain.ValueObjects;

namespace LinkShrink.Domain.Aggregates;

public sealed class User : AggregateRoot<Guid>
{
    private User()
    {
    }

    private User(
        Guid id,
        Email email,
        string passwordHash,
        DateTimeOffset createdAt)
        : base(id)
    {
        Email = email;
        PasswordHash = passwordHash;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public Email Email { get; private set; } = default!;

    public string PasswordHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static User Create(
        Guid id,
        Email email,
        string passwordHash,
        DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("User ID must be a non-empty GUID.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        return new User(id, email, passwordHash, now.ToUniversalTime());
    }

    public static User Rehydrate(
        Guid id,
        Email email,
        string passwordHash,
        DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("User ID must be a non-empty GUID.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        return new User(id, email, passwordHash, createdAt);
    }

    public void UpdatePasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
    }
}
