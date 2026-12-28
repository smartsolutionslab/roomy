using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Web.Http;

public static class ProducesErrorExtensions
{
    public static RouteHandlerBuilder ProducesError(this RouteHandlerBuilder builder, int statusCode, params Error[] examples)
    {
        foreach (var error in examples)
        {
            builder.WithMetadata(new ErrorExample(statusCode, new ErrorResponse(error.Code, error.Message)));
        }

        return builder.Produces<ErrorResponse>(statusCode);
    }
}
