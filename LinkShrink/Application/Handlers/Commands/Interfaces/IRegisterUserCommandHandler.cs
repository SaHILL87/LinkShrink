using LinkShrink.Application.Common;
using LinkShrink.Application.Models;

namespace LinkShrink.Application.Handlers.Commands.Interfaces;

public interface IRegisterUserCommandHandler
{
    Task<Result<RegisterUserResult>> HandleAsync(
        RegisterUserCommand command,
        CancellationToken cancellationToken = default);
}
