using Microsoft.Extensions.Configuration;
using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Infrastructure.Keycloak;

public sealed class KeycloakAdminConfigurationTests
{
    [Fact]
    public void Reads_the_address_the_realm_and_the_admin_credentials()
    {
        var (baseAddress, admin) = Configuration(("Keycloak:Realm", "other")).ReadKeycloakAdmin();

        baseAddress.ShouldBe(new Uri("https://keycloak.localhost/"));
        admin.Realm.ShouldBe("other");
        admin.AdminUsername.ShouldBe("admin");
        admin.AdminPassword.ShouldBe("admin-secret");
    }

    [Fact]
    public void Uses_the_realm_every_host_uses_when_none_is_configured() =>
        Configuration().ReadKeycloakAdmin().Admin.Realm.ShouldBe("roomy");

    [Theory]
    [InlineData("Keycloak:BaseAddress")]
    [InlineData("Keycloak:AdminUsername")]
    [InlineData("Keycloak:AdminPassword")]
    public void Names_the_setting_that_is_missing(string setting) =>
        Should.Throw<InvalidOperationException>(() => Configuration((setting, null)).ReadKeycloakAdmin())
            .Message.ShouldContain(setting);

    private static IConfiguration Configuration(params (string Key, string? Value)[] overrides)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Keycloak:BaseAddress"] = "https://keycloak.localhost/",
            ["Keycloak:AdminUsername"] = "admin",
            ["Keycloak:AdminPassword"] = "admin-secret",
        };

        foreach (var (key, value) in overrides)
        {
            settings[key] = value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }
}
