using LinkShrink.Application.Common;
using LinkShrink.Application.Models;

namespace LinkShrink.Application.Handlers.Commands.Interfaces;

public interface ILoginCommandHandler
{
    Task<Result<LoginResult>> HandleAsync(
        LoginCommand command,
        CancellationToken cancellationToken = default);
}
