using LinkShrink.Api.Contracts.Requests;
using LinkShrink.Api.Contracts.Responses;
using LinkShrink.Api.Extensions;
using LinkShrink.Application.Handlers.Commands.Interfaces;
using LinkShrink.Application.Handlers.Queries.Interfaces;
using LinkShrink.Application.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LinkShrink.Api.Controllers.v1;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IRegisterUserCommandHandler _registerHandler;
    private readonly ILoginCommandHandler _loginHandler;
    private readonly IGetCurrentUserQueryHandler _currentUserHandler;

    public AuthController(
        IRegisterUserCommandHandler registerHandler,
        ILoginCommandHandler loginHandler,
        IGetCurrentUserQueryHandler currentUserHandler)
    {
        _registerHandler = registerHandler ?? throw new ArgumentNullException(nameof(registerHandler));
        _loginHandler = loginHandler ?? throw new ArgumentNullException(nameof(loginHandler));
        _currentUserHandler = currentUserHandler ?? throw new ArgumentNullException(nameof(currentUserHandler));
    }

    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthUserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _registerHandler.HandleAsync(
            new RegisterUserCommand(request.Email, request.Password),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return this.ToActionResult(result.Error!, "Invalid registration request");
        }

        var value = result.Value!;
        return Created(
            "/api/v1/auth/me",
            new AuthUserResponse(value.Id, value.Email));
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _loginHandler.HandleAsync(
            new LoginCommand(request.Email, request.Password),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return this.ToActionResult(result.Error!, "Invalid login request");
        }

        var value = result.Value!;
        return Ok(new LoginResponse(value.AccessToken, value.TokenType, value.ExpiresInSeconds));
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(AuthUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        if (!User.TryGetAuthenticatedUserId(out var userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Authentication is required.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await _currentUserHandler.HandleAsync(
            new GetCurrentUserQuery(userId),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return this.ToActionResult(result.Error!);
        }

        var value = result.Value!;
        return Ok(new AuthUserResponse(value.Id, value.Email));
    }
}
