using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Common;
using NexaCart.Application.Common.Exceptions;
using NexaCart.Application.Common.Models;
using NexaCart.Domain.Common;

namespace NexaCart.API.Middleware;

public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ToProblemDetails(exception);

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandledException(logger, exception);
        }
        else if (exception is ServiceUnavailableException unavailable)
        {
            // Nobody did anything wrong, but somebody has to know.
            LogServiceUnavailable(logger, unavailable.Code, exception);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        var context = new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        };

        // The service writes nothing when the Accept header excludes JSON. Errors are JSON all the same.
        if (!await problemDetailsService.TryWriteAsync(context))
        {
            ApiProblemDetails.Customize(context);
            await httpContext.Response.WriteAsJsonAsync(
                problem, options: null, contentType: "application/problem+json", cancellationToken);
        }

        return true;
    }

    private static ProblemDetails ToProblemDetails(Exception exception) => exception switch
    {
        ValidationException ex => ApiProblemDetails.Create(
            StatusCodes.Status400BadRequest,
            "validation_failed",
            "Validation failed",
            [.. ex.Errors.Select(ApiProblemDetails.ToApiError)]),
        BadHttpRequestException ex => ApiProblemDetails.Create(
            ex.StatusCode, "invalid_request", "The request is not valid"),
        ConflictException { Fields.Count: > 0 } ex => ApiProblemDetails.Create(
            ToStatus(ex), ex.Code, ex.Message, [.. ex.Fields.Select(field => new ApiError(field, ex.Code, ex.Message))]),
        ExpectedException ex => ApiProblemDetails.Create(ToStatus(ex), ex.Code, ex.Message),
        _ => ApiProblemDetails.Create(
            StatusCodes.Status500InternalServerError, "unexpected_error", "An unexpected error occurred")
    };

    private static int ToStatus(ExpectedException exception) => exception switch
    {
        UnauthorizedException => StatusCodes.Status401Unauthorized,
        ForbiddenException => StatusCodes.Status403Forbidden,
        NotFoundException => StatusCodes.Status404NotFound,
        ConflictException or InvalidStateException => StatusCodes.Status409Conflict,
        ServiceUnavailableException => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status422UnprocessableEntity
    };

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "An external service failed: {Code}")]
    private static partial void LogServiceUnavailable(ILogger logger, string code, Exception exception);
}
