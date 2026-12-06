using LinkShrink.Application.Common;
using LinkShrink.Application.Models;

namespace LinkShrink.Application.Handlers.Commands;

public interface IShortenUrlCommandHandler
{
    Task<Result<ShortenUrlResult>> HandleAsync(
        ShortenUrlCommand command,
        CancellationToken cancellationToken = default);
}
