using LinkShrink.Domain.Aggregates;

namespace LinkShrink.Domain.Interfaces;

public sealed class UserInsertResult
{
    private UserInsertResult(UserInsertOutcome outcome, User? user)
    {
        Outcome = outcome;
        User = user;
    }

    public UserInsertOutcome Outcome { get; }

    public User? User { get; }

    public static UserInsertResult Created(User user) =>
        new(UserInsertOutcome.Created, user ?? throw new ArgumentNullException(nameof(user)));

    public static UserInsertResult DuplicateEmail() =>
        new(UserInsertOutcome.DuplicateEmail, null);
}

public enum UserInsertOutcome
{
    Created,
    DuplicateEmail
}
