using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using WorkoutLogAPI.Exceptions;
using WorkoutLogAPI.Extensions;

namespace WorkoutLogAPI.Middleware;

// Centralized exception -> HTTP response mapping
public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // FieldValidationException carries a per-field error dictionary that needs to be
        // shaped into a ValidationProblem-style body (title + errors), matching what
        // [ApiController]'s automatic model-binding validation failures already return.
        if (exception is FieldValidationException fieldValidationException)
        {
            logger.LogWarning(exception, "Handled exception: {Message}", exception.Message);

            var validationProblemDetails = new ValidationProblemDetails(fieldValidationException.Errors.ToModelState())
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation failed"
            };

            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await httpContext.Response.WriteAsJsonAsync(validationProblemDetails, cancellationToken);
            return true;
        }

        // NOTE: order matters - ConflictException derives from InvalidOperationException,
        // so it must be matched before it.
        var (statusCode, title) = exception switch
        {
            KeyNotFoundException => (StatusCodes.Status404NotFound, exception.Message),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, exception.Message),
            ConflictException => (StatusCodes.Status409Conflict, exception.Message),
            ArgumentException => (StatusCodes.Status400BadRequest, exception.Message),
            InvalidOperationException => (StatusCodes.Status400BadRequest, exception.Message),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception: {Message}", exception.Message);
        }
        else
        {
            logger.LogWarning(exception, "Handled exception: {Message}", exception.Message);
        }

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(new { title }, cancellationToken);
        return true;
    }
}
