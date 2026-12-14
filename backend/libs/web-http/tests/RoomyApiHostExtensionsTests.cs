using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Shouldly;
using SmartSolutionsLab.Roomy.Web.Http;

namespace SmartSolutionsLab.Roomy.Web.Http.Tests;

public class RoomyApiHostExtensionsTests
{
    private static readonly Uri keycloak = new("https://keycloak.localhost");

    [Fact]
    public void AddRoomyApiDefaults_registers_the_shared_bootstrap_services()
    {
        var builder = WebApplication.CreateBuilder();

        builder.AddRoomyApiDefaults(keycloak, "roomy");

        builder.Services.ShouldContain(descriptor => descriptor.ServiceType == typeof(IExceptionHandler));
        builder.Services.ShouldContain(descriptor => descriptor.ServiceType == typeof(IConfigureOptions<JwtBearerOptions>));
        builder.Services.ShouldContain(descriptor => descriptor.ServiceType == typeof(IAuthorizationService));
    }

    [Fact]
    public void AddRoomyApiDefaults_pins_the_openapi_document_version_to_3_1()
    {
        var builder = WebApplication.CreateBuilder();

        builder.AddRoomyApiDefaults(keycloak, "roomy");

        using var services = builder.Services.BuildServiceProvider();
        var documentOptions = services.GetRequiredService<IOptionsMonitor<OpenApiOptions>>().Get("v1");
        documentOptions.OpenApiVersion.ShouldBe(OpenApiSpecVersion.OpenApi3_1);
    }

    [Fact]
    public async Task UseRoomyApiPipeline_writes_nothing_to_standard_error_when_emitting_the_openapi_document()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["OpenApi:EmitDocument"] = "true";
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddRoomyApiDefaults(keycloak, "roomy");
        await using var app = builder.Build();
        app.Lifetime.ApplicationStarted.Register(app.Lifetime.StopApplication);

        // The build-time getdocument tool fails the build on any standard-error output, so the emit must not
        // write there. Console.Error is process-global; restore it in a finally.
        var standardError = new StringWriter();
        var originalStandardError = Console.Error;
        Console.SetError(standardError);
        int exitCode;
        try
        {
            exitCode = await app.UseRoomyApiPipeline([]).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        }
        finally
        {
            Console.SetError(originalStandardError);
        }

        exitCode.ShouldBe(0);
        standardError.ToString().ShouldBeEmpty();
    }
}
