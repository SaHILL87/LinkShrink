using LinkShrink.Application.Common;
using LinkShrink.Application.Handlers.Queries.Interfaces;
using LinkShrink.Application.Models;
using LinkShrink.Domain.Interfaces;

namespace LinkShrink.Application.Handlers.Queries.Implementations;

public sealed class GetCurrentUserQueryHandler : IGetCurrentUserQueryHandler
{
    private readonly IUserRepository _userRepository;

    public GetCurrentUserQueryHandler(IUserRepository userRepository)
    {
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
    }

    public async Task<Result<CurrentUserResult>> HandleAsync(
        GetCurrentUserQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.UserId == Guid.Empty)
        {
            return Result<CurrentUserResult>.Failure(
                AppError.Unauthorized("unauthorized", "Authentication is required."));
        }

        var user = await _userRepository.FindByIdAsync(query.UserId, cancellationToken);
        if (user is null)
        {
            return Result<CurrentUserResult>.Failure(
                AppError.Unauthorized("unauthorized", "Authenticated user was not found."));
        }

        return Result<CurrentUserResult>.Success(new CurrentUserResult(user.Id, user.Email.Value));
    }
}
