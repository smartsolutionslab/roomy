using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Shouldly;

namespace SmartSolutionsLab.Roomy.Infrastructure.Authentication.Tests;

public sealed class KeycloakJwtBearerRoleClaimsTests
{
    [Fact]
    public async Task A_validated_token_carries_its_realm_roles_as_role_claims()
    {
        var principal = await ValidateAsync("""{"roles":["employee","administrator"]}""");

        principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ShouldBe(["employee", "administrator"]);
    }

    [Fact]
    public async Task A_validated_token_with_a_malformed_realm_access_claim_carries_no_role()
    {
        var principal = await ValidateAsync("not-json");

        principal.FindAll(ClaimTypes.Role).ShouldBeEmpty();
    }

    private static async Task<ClaimsPrincipal> ValidateAsync(string realmAccess)
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);
        builder.Services.AddKeycloakJwtBearer(
            new Uri("https://keycloak.localhost"), "roomy", builder.Environment, new ConfigurationBuilder().Build());
        using var host = builder.Build();
        var options = host.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var scheme = new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, displayName: null, typeof(JwtBearerHandler));
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("realm_access", realmAccess)], "Test"));

        await options.Events.TokenValidated(new TokenValidatedContext(new DefaultHttpContext(), scheme, options) { Principal = principal });

        return principal;
    }
}
