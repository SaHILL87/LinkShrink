namespace LinkShrink.Application.Models;

public sealed record RegisterUserCommand(string? Email, string? Password);
