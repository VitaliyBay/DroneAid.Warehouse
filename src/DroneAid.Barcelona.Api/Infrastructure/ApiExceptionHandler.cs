using System.Diagnostics;
using DroneAid.Barcelona.Api.Contracts;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace DroneAid.Barcelona.Api.Infrastructure;

/// <summary>
/// Turns every exception that no controller handled into the standard error body. The details go to the log
/// (with the trace id); the client only gets a generic message and the trace id, so nothing internal leaks.
/// </summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    /// <summary>The (non-standard but widely used) status for "the client closed the connection".</summary>
    private const int ClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            // The caller went away; there is nobody to answer and nothing went wrong on our side.
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        if (exception is BadHttpRequestException badRequest)
        {
            // A client problem (body too large, cut off, malformed): keep Kestrel's status (400, 413, 408...), no error log.
            logger.LogInformation("The request was refused with {StatusCode}: {Reason} (trace {TraceId})", badRequest.StatusCode, badRequest.GetType().Name, traceId);
            await Write(
                httpContext,
                badRequest.StatusCode,
                new ApiError("request.invalid", "The request is not valid.", new { traceId }),
                cancellationToken);
            return true;
        }

        if (exception is DbUpdateException update && update.IsUniqueViolation())
        {
            // A handled condition, not a fault: no stack trace, and no PostgreSQL "Key (...)=(...)" detail text in the log.
            logger.LogInformation("A save was refused by a unique index (trace {TraceId})", traceId);
            await Write(
                httpContext,
                StatusCodes.Status409Conflict,
                new ApiError("request.conflict", "The data conflicts with something that already exists.", new { traceId }),
                cancellationToken);
            return true;
        }

        logger.LogError(exception, "Unhandled exception on {Method} {Path} (trace {TraceId})", httpContext.Request.Method, httpContext.Request.Path, traceId);
        await Write(
            httpContext,
            StatusCodes.Status500InternalServerError,
            new ApiError("server.error", "Something went wrong on the server. Try again later.", new { traceId }),
            cancellationToken);
        return true;
    }

    private static async Task Write(HttpContext httpContext, int status, ApiError error, CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(error.ToBody(), cancellationToken);
    }
}
