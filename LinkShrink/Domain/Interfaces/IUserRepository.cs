using LinkShrink.Domain.Aggregates;
using LinkShrink.Domain.ValueObjects;

namespace LinkShrink.Domain.Interfaces;

public interface IUserRepository
{
    Task<User?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<User?> FindByEmailAsync(Email email, CancellationToken cancellationToken = default);

    Task<UserInsertResult> InsertAsync(User user, CancellationToken cancellationToken = default);

    Task UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken cancellationToken = default);
}
