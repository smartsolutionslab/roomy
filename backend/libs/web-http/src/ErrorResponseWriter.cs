using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace SmartSolutionsLab.Roomy.Web.Http;

public sealed class ErrorResponseWriter : IProblemDetailsWriter
{
    public bool CanWrite(ProblemDetailsContext context) => true;

    public ValueTask WriteAsync(ProblemDetailsContext context)
    {
        var httpContext = context.HttpContext;
        var reason = ReasonPhrases.GetReasonPhrase(httpContext.Response.StatusCode);
        var code = reason.ToLowerInvariant().Replace(' ', '_');

        return new(httpContext.Response.WriteAsJsonAsync(new ErrorResponse(code, reason), httpContext.RequestAborted));
    }
}
