using JasperFx;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using SmartSolutionsLab.Roomy.Infrastructure.Authentication;
using SmartSolutionsLab.Roomy.ServiceDefaults;

namespace SmartSolutionsLab.Roomy.Web.Http;

public static class RoomyApiHostExtensions
{
    // The default-realm host bootstrap: reads the Keycloak base address + realm from configuration
    // (the identity host uses the typed overload instead, because it needs the admin realm/credentials).
    public static WebApplicationBuilder AddRoomyApiDefaults(this WebApplicationBuilder builder)
    {
        var (keycloakBaseAddress, realm) = builder.Configuration.ReadKeycloak();
        return builder.AddRoomyApiDefaults(keycloakBaseAddress, realm);
    }

    public static WebApplicationBuilder AddRoomyApiDefaults(this WebApplicationBuilder builder, Uri keycloakBaseAddress, string realm)
    {
        builder.AddServiceDefaults();

        builder.Services.AddOpenApi(options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
            options.CreateSchemaReferenceId = EndpointSchemaIds.ForEndpointDto;

            var signIn = new KeycloakSignInTransformer(KeycloakRealm.Address(keycloakBaseAddress, realm));
            options.AddDocumentTransformer(signIn);
            options.AddOperationTransformer(signIn);
            options.AddOperationTransformer<EndpointExampleTransformer>();
        });
        builder.Services.AddRoomyExceptionHandling();
        builder.Services.AddKeycloakJwtBearer(keycloakBaseAddress, realm, builder.Environment, builder.Configuration);

        return builder;
    }

    public static async Task<int> UseRoomyApiPipeline(this WebApplication app, string[] args)
    {
        app.MapDefaultEndpoints();

        app.UseRoomyExceptionHandling();

        app.UseAuthentication();
        app.UseAuthorization();

        // Serves the document at /openapi/v1.json. The service is internal — the gateway has no /openapi
        // route (ADR-0030) — so it is mapped in every environment for local tooling and the codegen emit.
        app.MapOpenApi();

        // Emitting the OpenAPI spec (ADR-0036) runs the host under `getdocument`, which fails the build on any
        // standard-error output. The JasperFx 3 dispatcher writes its command discovery there (JasperFx GH-1328),
        // so the emit runs the plain host and never enters it.
        if (app.Configuration.IsEmittingOpenApiDocument())
        {
            await app.RunAsync();
            return 0;
        }

        // RunJasperFxCommands instead of Run so the Wolverine code-generation commands are available
        // (ADR-0034): `dotnet run -- codegen write` regenerates the committed handler code. With no arguments
        // (how Aspire launches the service) it just runs the host. WebApplicationFactory-based tests set
        // JasperFxEnvironment.AutoStartHost so this dispatcher still starts the host they intercept.
        return await app.RunJasperFxCommands(args);
    }
}
