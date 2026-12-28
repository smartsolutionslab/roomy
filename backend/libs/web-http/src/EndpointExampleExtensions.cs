using Microsoft.AspNetCore.Builder;

namespace SmartSolutionsLab.Roomy.Web.Http;

public static class EndpointExampleExtensions
{
    public static RouteHandlerBuilder WithRequestExample<TBody>(this RouteHandlerBuilder builder, TBody body)
        where TBody : notnull =>
        builder.WithMetadata(new RequestExample(body));

    public static RouteHandlerBuilder WithResponseExample<TBody>(this RouteHandlerBuilder builder, int statusCode, TBody body)
        where TBody : notnull =>
        builder.WithMetadata(new ResponseExample(statusCode, body));
}
