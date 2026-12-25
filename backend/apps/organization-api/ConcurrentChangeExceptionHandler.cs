using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Roomy.Web.Http;

namespace SmartSolutionsLab.Roomy.Organization.Api;

internal sealed class ConcurrentChangeExceptionHandler : IExceptionHandler
{
    private const string ConcurrentChangeCode = "concurrent_change";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateConcurrencyException) return false;

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        await httpContext.Response.WriteAsJsonAsync(
            new ErrorResponse(ConcurrentChangeCode, "Someone else changed this at the same time. Please try again."),
            cancellationToken);

        return true;
    }
}
