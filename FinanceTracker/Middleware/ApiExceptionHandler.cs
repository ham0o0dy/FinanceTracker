using FinanceTracker.BusinessLogic.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Middleware;

// Turns exceptions into ProblemDetails (RFC 9457) with the media type application/problem+json.
// IProblemDetailsService picks the media type, so WriteAsJsonAsync (application/json) is not used.
public class ApiExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // The client already gave up (for example a timeout), so there is nobody to answer.
        if (httpContext.RequestAborted.IsCancellationRequested)
            return true;

        int statusCode;
        string detail;

        if (exception is ApiException apiException)
        {
            statusCode = apiException.StatusCode;
            detail = apiException.Message;
        }
        else
        {
            // No exception details go to the client, but the cause is written to the log.
            logger.LogError(exception, "Unexpected error on {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
            statusCode = StatusCodes.Status500InternalServerError;
            detail = "An unexpected error occurred.";
        }

        httpContext.Response.StatusCode = statusCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = TitleFor(statusCode),
                Detail = detail,
                Type = TypeFor(statusCode)
            }
        });
    }

    private static string TitleFor(int statusCode) => statusCode switch
    {
        400 => "Bad request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not found",
        409 => "Conflict",
        _ => "Server error"
    };

    private static string TypeFor(int statusCode) => statusCode switch
    {
        400 => "https://tools.ietf.org/html/rfc9110#section-15.5.1",
        401 => "https://tools.ietf.org/html/rfc9110#section-15.5.2",
        403 => "https://tools.ietf.org/html/rfc9110#section-15.5.4",
        404 => "https://tools.ietf.org/html/rfc9110#section-15.5.5",
        409 => "https://tools.ietf.org/html/rfc9110#section-15.5.10",
        _ => "https://tools.ietf.org/html/rfc9110#section-15.6.1"
    };
}
