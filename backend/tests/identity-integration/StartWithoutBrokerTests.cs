using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Api;

namespace SmartSolutionsLab.Roomy.Identity.IntegrationTests;

public sealed class StartWithoutBrokerTests
{
    [Fact]
    public async Task The_host_starts_without_a_broker_when_messaging_is_disabled()
    {
        await using var app = new WebApplicationFactory<IdentityApiHost>().WithWebHostBuilder(webHost =>
        {
            webHost.UseSetting("ConnectionStrings:identity", "Host=localhost;Database=identity;Username=ci;Password=ci");
            webHost.UseSetting("Keycloak:BaseAddress", "http://keycloak.localhost");
            webHost.UseSetting("Keycloak:AdminUsername", "admin");
            webHost.UseSetting("Keycloak:AdminPassword", "admin");
            webHost.UseSetting("Messaging:Enabled", "false");
        });

        var response = await app.CreateClient().GetAsync("/alive", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
