using System.Text.Json;
using Shouldly;

namespace SmartSolutionsLab.Roomy.Gateway.Tests;

// Guards the contract the BFF auth depends on. The gateway builds the signed-in identity from the ID
// token + UserInfo and then flattens realm_access.roles (BffAuthenticationExtensions.FlattenRealmRoles).
// Keycloak's default "roles" scope emits realm_access into the access token ONLY, so the roomy-bff client
// must carry a realm-roles mapper that also writes it into the ID token and UserInfo — otherwise the SPA
// session reports no roles and administrators lose their admin views even though Keycloak granted the role.
public sealed class KeycloakRealmImportTests
{
    private static JsonElement Realm()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "keycloak", "roomy-realm.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));

        return document.RootElement.Clone();
    }

    private static JsonElement BffClient() => Client("roomy-bff");

    private static JsonElement DocsClient() => Client("roomy-scalar");

    private static JsonElement Client(string clientId) =>
        Realm()
            .GetProperty("clients")
            .EnumerateArray()
            .Single(client => client.GetProperty("clientId").GetString() == clientId);

    private static JsonElement RealmRolesMapperConfig()
    {
        var mapper = BffClient().GetProperty("protocolMappers")
            .EnumerateArray()
            .Single(candidate => candidate.GetProperty("protocolMapper").GetString() == "oidc-usermodel-realm-role-mapper");

        return mapper.GetProperty("config");
    }

    [Fact]
    public void Bff_client_emits_realm_roles_into_the_id_token_and_userinfo()
    {
        var config = RealmRolesMapperConfig();

        config.GetProperty("claim.name").GetString().ShouldBe("realm_access.roles");
        // The fix: realm_access must reach the ID token and UserInfo, not only the access token.
        config.GetProperty("id.token.claim").GetString().ShouldBe("true");
        config.GetProperty("userinfo.token.claim").GetString().ShouldBe("true");
    }

    [Theory]
    [InlineData("ssoSessionIdleTimeout")]
    [InlineData("ssoSessionMaxLifespan")]
    public void A_sign_in_lasts_ten_hours(string sessionTime)
    {
        var realm = Realm();

        realm.TryGetProperty(sessionTime, out var seconds).ShouldBeTrue();
        TimeSpan.FromSeconds(seconds.GetInt32()).ShouldBe(TimeSpan.FromHours(10));
    }

    [Fact]
    public void Bff_client_may_not_request_offline_access()
    {
        BffClient().GetProperty("optionalClientScopes").EnumerateArray().ShouldBeEmpty();
    }

    [Fact]
    public void Docs_client_signs_in_without_a_secret_and_only_with_pkce()
    {
        var client = DocsClient();

        client.GetProperty("publicClient").GetBoolean().ShouldBeTrue();
        client.TryGetProperty("secret", out _).ShouldBeFalse();
        client.GetProperty("standardFlowEnabled").GetBoolean().ShouldBeTrue();
        client.GetProperty("implicitFlowEnabled").GetBoolean().ShouldBeFalse();
        client.GetProperty("directAccessGrantsEnabled").GetBoolean().ShouldBeFalse();
        client.GetProperty("attributes").GetProperty("pkce.code.challenge.method").GetString().ShouldBe("S256");
        client.GetProperty("optionalClientScopes").EnumerateArray().ShouldBeEmpty();
    }

    [Fact]
    public void Docs_client_returns_only_to_the_local_api_reference()
    {
        DocsClient().GetProperty("redirectUris").EnumerateArray().Select(uri => uri.GetString())
            .ShouldBe(["http://localhost:7444/"]);
    }

    [Fact]
    public void Docs_client_tokens_carry_the_user_id_and_roles_the_apis_read()
    {
        var claims = DocsClient().GetProperty("protocolMappers").EnumerateArray()
            .Select(mapper => mapper.GetProperty("config"))
            .Where(config => config.GetProperty("access.token.claim").GetString() == "true")
            .Select(config => config.GetProperty("claim.name").GetString());

        claims.ShouldBe(["roomy_user_id", "realm_access.roles"], ignoreOrder: true);
    }
}
