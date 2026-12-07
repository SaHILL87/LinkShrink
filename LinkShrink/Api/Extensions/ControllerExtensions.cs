using System.Security.Claims;
using LinkShrink.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace LinkShrink.Api.Extensions;

internal static class ControllerExtensions
{
    public static bool TryGetAuthenticatedUserId(this ClaimsPrincipal user, out Guid userId)
    {
        if (user.Identity?.IsAuthenticated == true)
        {
            var rawUserId = user.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? user.FindFirstValue("sub");

            if (Guid.TryParse(rawUserId, out userId) && userId != Guid.Empty)
            {
                return true;
            }
        }

        userId = Guid.Empty;
        return false;
    }

    public static IActionResult ToActionResult(
        this ControllerBase controller,
        AppError error,
        string validationTitle = "One or more validation errors occurred.")
    {
        return error.Type switch
        {
            ErrorType.Validation => controller.ValidationProblem(new ValidationProblemDetails(
                error.FieldErrors is not null
                    ? new Dictionary<string, string[]>(error.FieldErrors, StringComparer.Ordinal)
                    : new Dictionary<string, string[]>(StringComparer.Ordinal)
                    {
                        ["request"] = [error.Message]
                    })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = validationTitle,
                Detail = error.Message
            }),

            ErrorType.Unauthorized => controller.Problem(
                title: "Unauthorized",
                detail: error.Message,
                statusCode: StatusCodes.Status401Unauthorized),

            ErrorType.NotFound => controller.Problem(
                title: "Not Found",
                detail: error.Message,
                statusCode: StatusCodes.Status404NotFound),

            ErrorType.Conflict => controller.Problem(
                title: "Conflict",
                detail: error.Message,
                statusCode: StatusCodes.Status409Conflict),

            ErrorType.ServiceUnavailable => controller.Problem(
                title: "Service Unavailable",
                detail: error.Message,
                statusCode: StatusCodes.Status503ServiceUnavailable),

            _ => controller.Problem(
                title: "Request Failed",
                detail: error.Message,
                statusCode: StatusCodes.Status400BadRequest)
        };
    }
}
