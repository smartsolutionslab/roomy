using System.Security.Claims;
using Shouldly;

namespace SmartSolutionsLab.Roomy.Infrastructure.Authentication.Tests;

public sealed class KeycloakRealmRolesTests
{
    [Fact]
    public void Flattens_realm_access_roles_into_role_claims() =>
        RolesFrom("""{"roles":["employee","administrator"]}""").ShouldBe(["employee", "administrator"]);

    [Fact]
    public void Adds_nothing_without_a_principal() =>
        Should.NotThrow(() => KeycloakRealmRoles.AddRoleClaims(null));

    [Fact]
    public void Adds_nothing_when_there_is_no_realm_access_claim()
    {
        var principal = PrincipalWith(new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()));

        KeycloakRealmRoles.AddRoleClaims(principal);

        principal.Claims.ShouldNotContain(claim => claim.Type == ClaimTypes.Role);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-json")]
    [InlineData("""{"roles":["administrator"]""")]
    [InlineData("""{"roles":["administrator"]} trailing""")]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("\"administrator\"")]
    [InlineData("""["administrator"]""")]
    [InlineData("""{"other":"administrator"}""")]
    [InlineData("""{"roles":null}""")]
    [InlineData("""{"roles":"administrator"}""")]
    [InlineData("""{"roles":{"administrator":true}}""")]
    [InlineData("""{"roles":["administrator","\ud800"]}""")]
    public void Adds_nothing_when_the_claim_is_malformed(string realmAccess) =>
        RolesFrom(realmAccess).ShouldBeEmpty();

    [Fact]
    public void Adds_nothing_when_the_claim_is_not_valid_unicode() =>
        RolesFrom("{\"roles\":[\"administrator\",\"" + '\ud800' + "\"]}").ShouldBeEmpty();

    [Fact]
    public void Skips_blank_and_non_string_role_entries() =>
        RolesFrom("""{"roles":["employee",""," ",42,null,["administrator"],{"name":"administrator"},"viewer"]}""")
            .ShouldBe(["employee", "viewer"]);

    [Fact]
    public void Is_idempotent_and_does_not_duplicate_role_claims()
    {
        var principal = PrincipalWith(new Claim("realm_access", """{"roles":["administrator","administrator"]}"""));

        KeycloakRealmRoles.AddRoleClaims(principal);
        KeycloakRealmRoles.AddRoleClaims(principal);

        principal.Claims.Count(claim => claim is { Type: ClaimTypes.Role, Value: "administrator" })
            .ShouldBe(1);
    }

    private static string[] RolesFrom(string realmAccess)
    {
        var principal = PrincipalWith(new Claim("realm_access", realmAccess));

        KeycloakRealmRoles.AddRoleClaims(principal);

        return [.. principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value)];
    }

    private static ClaimsPrincipal PrincipalWith(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, authenticationType: "Test"));
}
