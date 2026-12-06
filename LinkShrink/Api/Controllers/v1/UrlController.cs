using System.Security.Claims;
using LinkShrink.Api.Contracts.Requests;
using LinkShrink.Api.Contracts.Responses;
using LinkShrink.Application.Common;
using LinkShrink.Application.Handlers.Commands;
using LinkShrink.Application.Models;
using LinkShrink.Infrastructure.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace LinkShrink.Api.Controllers.v1;

[ApiController]
[Route("api/v1/urls/shrink")]
public sealed class UrlController : ControllerBase
{
    private readonly IShortenUrlCommandHandler _shortenUrlHandler;
    private readonly DevelopmentAuthOptions _developmentAuthOptions;

    public UrlController(
        IShortenUrlCommandHandler shortenUrlHandler,
        IOptions<DevelopmentAuthOptions> developmentAuthOptions)
    {
        _shortenUrlHandler = shortenUrlHandler ?? throw new ArgumentNullException(nameof(shortenUrlHandler));
        _developmentAuthOptions = developmentAuthOptions?.Value ?? throw new ArgumentNullException(nameof(developmentAuthOptions));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ShortenUrlResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ShortenUrlResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ShortenUrl(
        [FromBody] ShortenUrlRequest request,
        CancellationToken cancellationToken)
    {
        var userId = ResolveOwnerUserId();
        var command = new ShortenUrlCommand(
            request.LongUrl,
            request.TtlSeconds,
            request.ExpiresAt,
            userId);

        var result = await _shortenUrlHandler.HandleAsync(command, cancellationToken);
        if (!result.IsSuccess)
        {
            return MapError(result.Error!);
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

    private string ResolveOwnerUserId()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var claimUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub");

            if (!string.IsNullOrWhiteSpace(claimUserId))
            {
                return claimUserId;
            }
        }

        // Auth is not enforced yet; use configured development header/default or anonymous fallback.
        if (_developmentAuthOptions.Enabled)
        {
            if (!string.IsNullOrWhiteSpace(_developmentAuthOptions.HeaderName) &&
                Request.Headers.TryGetValue(_developmentAuthOptions.HeaderName, out var headerValues))
            {
                var headerUserId = headerValues.ToString().Trim();
                if (!string.IsNullOrWhiteSpace(headerUserId))
                {
                    return headerUserId;
                }
            }

            if (!string.IsNullOrWhiteSpace(_developmentAuthOptions.DefaultUserId))
            {
                return _developmentAuthOptions.DefaultUserId.Trim();
            }
        }

        return "anonymous";
    }

    private IActionResult MapError(AppError error)
    {
        if (error.Type == ErrorType.Validation)
        {
            var errors = error.FieldErrors is not null
                ? new Dictionary<string, string[]>(error.FieldErrors, StringComparer.Ordinal)
                : new Dictionary<string, string[]>(StringComparer.Ordinal)
                {
                    ["request"] = [error.Message]
                };

            return ValidationProblem(new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid URL shortening request",
                Detail = error.Message
            });
        }

        if (error.Type == ErrorType.ServiceUnavailable)
        {
            return Problem(
                title: "Service Unavailable",
                detail: error.Message,
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Problem(
            title: "Request Failed",
            detail: error.Message,
            statusCode: StatusCodes.Status400BadRequest);
    }
}
