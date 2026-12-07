using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.ValueObjects;
using Xunit;

namespace LinkShrink.Tests.Domain;

public sealed class UserAndEmailTests
{
    [Theory]
    [InlineData("  Asha@Example.COM ", "asha@example.com")]
    [InlineData("user+tag@sub.example.co.uk", "user+tag@sub.example.co.uk")]
    public void Email_TryCreate_TrimsAndLowercasesValidAddresses(string rawEmail, string expected)
    {
        var ok = Email.TryCreate(rawEmail, out var email, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(email);
        Assert.Equal(expected, email!.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign.example.com")]
    [InlineData("user@localhost")]
    [InlineData("user@.example.com")]
    [InlineData("user@example.com.")]
    [InlineData("user@exa..mple.com")]
    [InlineData("a@b@example.com")]
    [InlineData("bad user@example.com")]
    public void Email_TryCreate_RejectsInvalidAddresses(string? rawEmail)
    {
        var ok = Email.TryCreate(rawEmail, out var email, out var error);

        Assert.False(ok);
        Assert.Null(email);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void Email_TryCreate_RejectsOver320Chars()
    {
        var tooLong = new string('a', 60) + "@" + new string('b', 257) + ".com";
        Assert.True(tooLong.Length > Email.MaxLength);

        var ok = Email.TryCreate(tooLong, out var email, out _);

        Assert.False(ok);
        Assert.Null(email);
    }

    [Fact]
    public void User_CreateAndRehydrate_NormalizesTimestampAndAllowsPasswordHashUpdate()
    {
        var id = Guid.Parse("3f1c9a52-7b1e-4c2a-9d0e-5a6f1b2c3d4e");
        var email = Email.Create("Asha@Example.com");
        var now = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.FromHours(5.5));

        var user = User.Create(id, email, "hash-v1", now);

        Assert.Equal(id, user.Id);
        Assert.Equal("asha@example.com", user.Email.Value);
        Assert.Equal("hash-v1", user.PasswordHash);
        Assert.Equal(TimeSpan.Zero, user.CreatedAt.Offset);
        Assert.Equal(now.ToUniversalTime(), user.CreatedAt);

        user.UpdatePasswordHash("hash-v2");
        Assert.Equal("hash-v2", user.PasswordHash);

        var rehydrated = User.Rehydrate(id, email, "hash-v2", now);
        Assert.Equal(user.Id, rehydrated.Id);
        Assert.Equal(user.Email, rehydrated.Email);
    }
}
