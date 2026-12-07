namespace LinkShrink.Application.Interfaces;

public enum PasswordVerificationOutcome
{
    Failed,
    Success,
    SuccessRehashNeeded
}

public interface IPasswordHasher
{
    string HashPassword(Guid userId, string password);

    PasswordVerificationOutcome VerifyPassword(Guid userId, string passwordHash, string providedPassword);
}
