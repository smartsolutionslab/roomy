using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SmartSolutionsLab.Roomy.Gateway.Authentication;

namespace SmartSolutionsLab.Roomy.Gateway.IntegrationTests;

public sealed class GatewayHost(Uri keycloakAddress) : WebApplicationFactory<RoomyGatewayHost>
{
    public static readonly Uri PublicAddress = new("https://localhost:7443");

    private readonly ConcurrentQueue<IssuedTokens> issuedTokens = new();

    public IReadOnlyCollection<IssuedTokens> IssuedTokens => issuedTokens;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Authentication:Keycloak:Authority", keycloakAddress.OriginalString);
        builder.UseSetting("Authentication:Keycloak:ClientSecret", KeycloakFixture.ClientSecret);
        builder.UseSetting("Authentication:Keycloak:RequireHttpsMetadata", "false");

        builder.ConfigureTestServices(services =>
            services.Configure<OpenIdConnectOptions>(BffAuthenticationExtensions.OidcScheme, options =>
                options.Events.OnTokenResponseReceived = context =>
                {
                    var response = context.TokenEndpointResponse;
                    issuedTokens.Enqueue(new IssuedTokens(response.AccessToken, response.RefreshToken, response.IdToken));
                    return Task.CompletedTask;
                }));
    }
}
