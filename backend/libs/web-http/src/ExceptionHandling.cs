using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace SmartSolutionsLab.Roomy.Web.Http;

public static class ExceptionHandling
{
    public static IServiceCollection AddRoomyExceptionHandling(this IServiceCollection services)
    {
        services.AddExceptionHandler<ArgumentExceptionHandler>();

        // The first writer that can write wins, so this one has to be registered before the default writer.
        services.AddSingleton<IProblemDetailsWriter, ErrorResponseWriter>();
        services.AddProblemDetails();

        return services;
    }

    public static IApplicationBuilder UseRoomyExceptionHandling(this IApplicationBuilder app) =>
        app.UseExceptionHandler()
            .UseStatusCodePages();
}
