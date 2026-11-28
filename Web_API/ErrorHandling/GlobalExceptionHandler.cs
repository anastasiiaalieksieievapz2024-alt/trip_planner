using System.ComponentModel.DataAnnotations;
using Web_API.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Web_API.ErrorHandling;

/// <summary>Перехоплює необроблені винятки та повертає клієнту безпечну відповідь.</summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is PlannerAccessDeniedException or ValidationException)
        {
            var forbidden = exception is PlannerAccessDeniedException;
            var status = forbidden ? StatusCodes.Status403Forbidden : StatusCodes.Status400BadRequest;
            httpContext.Response.StatusCode = status;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = status,
                Title = forbidden ? "Forbidden" : "Invalid request",
                Detail = forbidden ? null : exception.Message
            }, cancellationToken);
            return true;
        }

        logger.LogError(exception, "Необроблений виняток під час обробки запиту {TraceId}",
            httpContext.TraceIdentifier);

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Внутрішня помилка сервера",
            Detail = "Під час обробки запиту сталася помилка. Спробуйте пізніше.",
            Instance = httpContext.Request.Path
        };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
