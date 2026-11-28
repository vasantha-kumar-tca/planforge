using Microsoft.AspNetCore.Diagnostics;

namespace ReqMapper.Api.Http;

/// <summary>
/// Keeps the status of a request the framework could not read (malformed JSON, wrong content type).
/// Without it, <c>UseExceptionHandler</c> reports such a client mistake as a 500.
/// </summary>
internal sealed class BadHttpRequestExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest)
        {
            return false;
        }

        httpContext.Response.StatusCode = badRequest.StatusCode;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
        });
    }
}
