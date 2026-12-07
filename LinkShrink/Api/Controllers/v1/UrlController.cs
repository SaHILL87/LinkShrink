using LinkShrink.Api.Contracts.Requests;
using LinkShrink.Api.Contracts.Responses;
using LinkShrink.Api.Extensions;
using LinkShrink.Application.Handlers.Commands.Interfaces;
using LinkShrink.Application.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LinkShrink.Api.Controllers.v1;

[ApiController]
[Authorize]
[Route("api/v1/urls/shrink")]
public sealed class UrlController : ControllerBase
{
    private readonly IShortenUrlCommandHandler _shortenUrlHandler;

    public UrlController(IShortenUrlCommandHandler shortenUrlHandler)
    {
        _shortenUrlHandler = shortenUrlHandler ?? throw new ArgumentNullException(nameof(shortenUrlHandler));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ShortenUrlResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ShortenUrlResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ShortenUrl(
        [FromBody] ShortenUrlRequest request,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetAuthenticatedUserId(out var userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Authentication is required.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var command = new ShortenUrlCommand(
            request.LongUrl,
            request.TtlSeconds,
            request.ExpiresAt,
            userId);

        var result = await _shortenUrlHandler.HandleAsync(command, cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToActionResult(result.Error!, "Invalid URL shortening request");
        }

        var value = result.Value!;
        var response = new ShortenUrlResponse(
            Id: value.Id,
            ShortCode: value.ShortCode,
            ShortUrl: value.ShortUrl,
            LongUrl: value.LongUrl,
            CreatedAt: value.CreatedAt,
            ExpiresAt: value.ExpiresAt);

        return value.IsCreated
            ? Created(value.ShortUrl, response)
            : Ok(response);
    }
}
