using HR.Application.ExceptionHandling.Exceptions;
using HR.Application.Shared;
using Microsoft.AspNetCore.Diagnostics;
using Serilog.Core;

namespace HR.API.ExceptionHandling
{
    public class GlobalExceptionHandler
        (ILogger<GlobalExceptionHandler> logger,
        IHostEnvironment env): IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            httpContext.Response.ContentType = "application/json";
            var traceId = httpContext.TraceIdentifier;

            if (exception is FluentValidation.ValidationException validationException)
            {

                var errors = validationException.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}").ToList();

                logger.LogWarning(
                    "Validation failed for {Method} {Path}. TraceId: {TraceId}. Errors: {@Errors}",
                    httpContext.Request.Method,
                    httpContext.Request.Path,
                    traceId,
                    errors);

                httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                var response = ApiResponse<object>.FailureResponse(errors, "Validation failed");

                await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
                return true;
            }

            if (exception is NotFoundException notFoundException)
            {
                logger.LogWarning(
                    "Resource not found for {Method} {Path}. TraceId: {TraceId}. Message: {Message}",
                    httpContext.Request.Method,
                    httpContext.Request.Path,
                    traceId,
                    notFoundException.Message);

                httpContext.Response.StatusCode = StatusCodes.Status404NotFound;
                var response = ApiResponse<object>.FailureResponse(
                    new List<string> { notFoundException.Message },
                    "Resource not found");

                await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
                return true;
            }

            logger.LogError(
                exception,
                "Unhandled exception occurred while processing {Method} {Path}. TraceId: {TraceId}",
                httpContext.Request.Method,
                httpContext.Request.Path,
                traceId);

            httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

            var errorDetails = env.IsDevelopment()
                ? new List<string> { exception.Message }
                : new List<string> { $"Please contact support with TraceId: {traceId}" };

            var serverErrorResponse = ApiResponse<object>.FailureResponse(
                new List<string> { exception.Message },
                "An unexpected internal error occurred"
                );

            await httpContext.Response.WriteAsJsonAsync(serverErrorResponse, cancellationToken);
            return true;
        }
    }
}
