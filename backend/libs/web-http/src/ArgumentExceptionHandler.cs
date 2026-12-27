using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace SmartSolutionsLab.Roomy.Web.Http;

public sealed class ArgumentExceptionHandler : IExceptionHandler
{
    private const string BadRequestCode = "bad_request";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ArgumentException argument) return false;

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        var field = (argument as InvalidFieldException)?.Field;
        await httpContext.Response.WriteAsJsonAsync(new ErrorResponse(BadRequestCode, argument.Message, field), cancellationToken);

        return true;
    }
}
