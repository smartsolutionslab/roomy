using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;
using Scalar.Aspire;
using Shouldly;

namespace SmartSolutionsLab.Roomy.AppHost.Tests;

public sealed class AppHostCompositionTests
{
    [Fact]
    public async Task Composes_the_identity_service_with_its_database_behind_the_gateway()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var model = application.Services.GetRequiredService<DistributedApplicationModel>();
        var resourceNames = model.Resources.Select(resource => resource.Name).ToList();

        resourceNames.ShouldContain("identity-api");
        resourceNames.ShouldContain("identity");
        resourceNames.ShouldContain("gateway");
        resourceNames.ShouldContain("keycloak");
        resourceNames.ShouldContain("postgres");
        resourceNames.ShouldContain("rabbitmq");
    }

    [Fact]
    public async Task Runs_the_migration_runner_to_completion_before_the_identity_service_starts()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var model = application.Services.GetRequiredService<DistributedApplicationModel>();

        model.Resources.Select(resource => resource.Name).ShouldContain("db-migrator");

        var identityApi = model.Resources.Single(resource => resource.Name == "identity-api");
        identityApi.Annotations.OfType<WaitAnnotation>().ShouldContain(wait => wait.Resource.Name == "db-migrator" && wait.WaitType == WaitType.WaitForCompletion);
    }

    [Fact]
    public async Task Composes_the_organization_service_with_its_database_gated_on_the_migration_runner()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var model = application.Services.GetRequiredService<DistributedApplicationModel>();
        var resourceNames = model.Resources.Select(resource => resource.Name).ToList();

        resourceNames.ShouldContain("organization-api");
        resourceNames.ShouldContain("organization");

        var organizationApi = model.Resources.Single(resource => resource.Name == "organization-api");
        organizationApi.Annotations.OfType<WaitAnnotation>().ShouldContain(wait => wait.Resource.Name == "db-migrator" && wait.WaitType == WaitType.WaitForCompletion);
    }

    [Fact]
    public async Task The_organization_service_waits_for_keycloak_so_admin_seeding_does_not_publish_before_identity_is_listening()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var model = application.Services.GetRequiredService<DistributedApplicationModel>();

        var organizationApi = model.Resources.Single(resource => resource.Name == "organization-api");
        organizationApi.Annotations.OfType<WaitAnnotation>().ShouldContain(wait => wait.Resource.Name == "keycloak" && wait.WaitType == WaitType.WaitUntilHealthy);
    }

    [Fact]
    public async Task Keycloak_and_the_gateway_get_the_client_secret_from_one_parameter()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(
            ["--Parameters:bff-client-secret=overridden-secret"], TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var model = application.Services.GetRequiredService<DistributedApplicationModel>();
        var secret = model.Resources.OfType<ParameterResource>().Single(parameter => parameter.Name == "bff-client-secret");

        secret.Secret.ShouldBeTrue();
        (await secret.GetValueAsync(TestContext.Current.CancellationToken)).ShouldBe("overridden-secret");
        (await EnvironmentOfAsync(application, "keycloak"))["ROOMY_BFF_CLIENT_SECRET"].ShouldBeSameAs(secret);
        (await EnvironmentOfAsync(application, "gateway"))["Authentication__Keycloak__ClientSecret"].ShouldBeSameAs(secret);
    }

    [Theory]
    [InlineData("bff-client-secret")]
    [InlineData("demo-password")]
    [InlineData("credential-encryption-key")]
    public async Task A_local_start_needs_no_setup_for_the_shared_credentials(string parameterName)
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var model = application.Services.GetRequiredService<DistributedApplicationModel>();
        var parameter = model.Resources.OfType<ParameterResource>().Single(candidate => candidate.Name == parameterName);

        parameter.Secret.ShouldBeTrue();
        (await parameter.GetValueAsync(TestContext.Current.CancellationToken)).ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Organization_and_attendance_get_the_same_company_identifier()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var company = (await EnvironmentOfAsync(application, "organization-api"))["Company__Id"];

        (await EnvironmentOfAsync(application, "attendance-api"))["Attendance__CompanyId"].ShouldBe(company);
    }

    [Fact]
    public async Task Composes_a_scalar_reference_and_an_openapi_link_for_each_context_api()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var model = application.Services.GetRequiredService<DistributedApplicationModel>();

        model.Resources.OfType<ScalarResource>().ShouldHaveSingleItem();

        foreach (var apiName in new[] { "identity-api", "organization-api", "attendance-api" })
        {
            var api = model.Resources.Single(resource => resource.Name == apiName);
            api.Annotations.OfType<ResourceUrlsCallbackAnnotation>().ShouldNotBeEmpty();
        }
    }

    [Fact]
    public async Task The_api_reference_signs_in_as_the_docs_client_with_pkce()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var model = application.Services.GetRequiredService<DistributedApplicationModel>();
        var keycloakEndpoint = model.Resources.Single(resource => resource.Name == "keycloak")
            .Annotations.OfType<EndpointAnnotation>().Single(endpoint => endpoint.Name == "http");
        keycloakEndpoint.UriScheme = "https";
        var containerNetwork = KnownNetworkIdentifiers.DefaultAspireContainerNetwork;
        keycloakEndpoint.AllAllocatedEndpoints.AddOrUpdateAllocatedEndpoint(
            containerNetwork,
            new AllocatedEndpoint(
                keycloakEndpoint, "keycloak.dev.internal", 8443, EndpointBindingMode.SingleAddress, targetPortExpression: null, containerNetwork));

        var scalar = model.Resources.OfType<ScalarResource>().Single();
        var environment = await EnvironmentOfAsync(application, scalar.Name);
        var references = JsonElement.Parse((string)environment["API_REFERENCE_CONFIG"]).EnumerateArray().ToList();

        references.Count.ShouldBe(3);
        foreach (var reference in references)
        {
            var flow = reference.GetProperty("authentication").GetProperty("securitySchemes").GetProperty("keycloak")
                .GetProperty("flows").GetProperty("authorizationCode");
            flow.GetProperty("x-scalar-client-id").GetString().ShouldBe("roomy-scalar");
            flow.GetProperty("x-usePkce").GetString().ShouldBe("SHA-256");
            flow.GetProperty("x-scalar-redirect-uri").GetString().ShouldBe("http://localhost:7444/");
            flow.GetProperty("tokenUrl").GetString().ShouldBe("https://keycloak.dev.internal:8443/realms/roomy/protocol/openid-connect/token");
        }

        scalar.Annotations.OfType<EndpointAnnotation>().Single().Port.ShouldBe(7444);
    }

    [Fact]
    public async Task Each_context_api_has_its_own_http_endpoint_so_they_do_not_collide_on_the_default_port()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_AppHost>(TestContext.Current.CancellationToken);
        await using var application = await builder.BuildAsync(TestContext.Current.CancellationToken);

        var model = application.Services.GetRequiredService<DistributedApplicationModel>();

        foreach (var apiName in new[] { "identity-api", "organization-api", "attendance-api" })
        {
            var api = model.Resources.Single(resource => resource.Name == apiName);
            api.Annotations.OfType<EndpointAnnotation>().ShouldContain(endpoint => endpoint.Name == "http");
        }
    }

    private static async Task<Dictionary<string, object>> EnvironmentOfAsync(DistributedApplication application, string resourceName)
    {
        var resource = application.Services.GetRequiredService<DistributedApplicationModel>().Resources
            .Single(candidate => candidate.Name == resourceName);
        var context = new EnvironmentCallbackContext(
            application.Services.GetRequiredService<DistributedApplicationExecutionContext>(),
            resource,
            cancellationToken: TestContext.Current.CancellationToken);

        foreach (var annotation in resource.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await annotation.Callback(context);
        }

        return context.EnvironmentVariables;
    }
}
