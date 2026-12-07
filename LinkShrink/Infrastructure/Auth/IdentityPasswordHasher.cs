using LinkShrink.Application.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace LinkShrink.Infrastructure.Auth;

public sealed class IdentityPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<PasswordHasherUser> _passwordHasher = new();

    public string HashPassword(Guid userId, string password)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID must be a non-empty GUID.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrEmpty(password);
        return _passwordHasher.HashPassword(new PasswordHasherUser(userId), password);
    }

    public PasswordVerificationOutcome VerifyPassword(
        Guid userId,
        string passwordHash,
        string providedPassword)
    {
        if (userId == Guid.Empty ||
            string.IsNullOrWhiteSpace(passwordHash) ||
            string.IsNullOrEmpty(providedPassword))
        {
            return PasswordVerificationOutcome.Failed;
        }

        var result = _passwordHasher.VerifyHashedPassword(
            new PasswordHasherUser(userId),
            passwordHash,
            providedPassword);

        return result switch
        {
            PasswordVerificationResult.Success => PasswordVerificationOutcome.Success,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordVerificationOutcome.SuccessRehashNeeded,
            _ => PasswordVerificationOutcome.Failed
        };
    }

    private sealed record PasswordHasherUser(Guid Id);
}
