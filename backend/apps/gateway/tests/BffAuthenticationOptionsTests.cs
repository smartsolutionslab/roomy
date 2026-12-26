using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using SmartSolutionsLab.Roomy.Gateway.Authentication;

namespace SmartSolutionsLab.Roomy.Gateway.Tests;

public sealed class BffAuthenticationOptionsTests
{
    [Fact]
    public void Applies_keycloak_client_settings_to_the_oidc_handler()
    {
        var options = ResolveOidcOptions();

        options.ClientId.ShouldBe("roomy-bff");
        options.ClientSecret.ShouldBe("test-secret");
        options.RequireHttpsMetadata.ShouldBeFalse();
    }

    [Fact]
    public void Builds_the_authority_from_the_keycloak_base_url_and_realm()
    {
        var options = ResolveOidcOptions();

        options.Authority.ShouldBe("http://localhost:8080/realms/roomy");
    }

    [Fact]
    public void Requests_no_offline_access()
    {
        var options = ResolveOidcOptions();

        string.Join(' ', options.Scope).ShouldBe("openid profile email");
    }

    [Fact]
    public async Task A_validated_token_carries_its_realm_roles_as_role_claims()
    {
        var principal = await ValidateAsync("""{"roles":["employee","administrator"]}""");

        principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ShouldBe(["employee", "administrator"]);
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("""["administrator"]""")]
    public async Task A_validated_token_with_a_malformed_realm_access_claim_carries_no_role(string realmAccess)
    {
        var principal = await ValidateAsync(realmAccess);

        principal.FindAll(ClaimTypes.Role).ShouldBeEmpty();
    }

    private static async Task<ClaimsPrincipal> ValidateAsync(string realmAccess)
    {
        var options = ResolveOidcOptions();
        var scheme = new AuthenticationScheme(BffAuthenticationExtensions.OidcScheme, displayName: null, typeof(OpenIdConnectHandler));
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("realm_access", realmAccess)], "Test"));

        await options.Events.TokenValidated(
            new TokenValidatedContext(new DefaultHttpContext(), scheme, options, principal, new AuthenticationProperties()));

        return principal;
    }

    private static OpenIdConnectOptions ResolveOidcOptions()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Authentication:Keycloak:Authority"] = "http://localhost:8080",
                    ["Authentication:Keycloak:Realm"] = "roomy",
                    ["Authentication:Keycloak:ClientId"] = "roomy-bff",
                    ["Authentication:Keycloak:ClientSecret"] = "test-secret",
                    ["Authentication:Keycloak:RequireHttpsMetadata"] = "false",
                })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddDataProtection();
        services.AddBffAuthentication();

        using var provider = services.BuildServiceProvider();

        return provider.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(BffAuthenticationExtensions.OidcScheme);
    }
}
