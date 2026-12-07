using LinkShrink.Application.Common;
using LinkShrink.Application.Models;

namespace LinkShrink.Application.Handlers.Queries.Interfaces;

public interface IGetCurrentUserQueryHandler
{
    Task<Result<CurrentUserResult>> HandleAsync(
        GetCurrentUserQuery query,
        CancellationToken cancellationToken = default);
}
