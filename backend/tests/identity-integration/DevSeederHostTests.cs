using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using SmartSolutionsLab.Roomy.DevSeeder;

namespace SmartSolutionsLab.Roomy.Identity.IntegrationTests;

public sealed class DevSeederHostTests
{
    private static readonly string[] settings =
    [
        "--environment=Development",
        "--ConnectionStrings:identity=Host=localhost;Database=identity",
        "--ConnectionStrings:organization=Host=localhost;Database=organization",
        "--ConnectionStrings:attendance=Host=localhost;Database=attendance",
        "--Keycloak:BaseAddress=http://keycloak.localhost",
        "--Keycloak:AdminUsername=admin",
        "--Keycloak:AdminPassword=secret",
        "--CredentialEncryption:ActiveKeyId=test",
        $"--CredentialEncryption:Keys:test={Convert.ToBase64String(new byte[32])}",
        "--Seed:CompanyId=0199a0b0-0000-7000-8000-000000000001",
        "--Seed:EmployeePassword=seed-password",
    ];

    [Fact]
    public void Builds_in_development_with_service_validation_on()
    {
        using var host = BuildDevelopmentHost();

        Should.Throw<InvalidOperationException>(() => host.Services.GetRequiredService<Seeder>())
            .Message.ShouldContain("from root provider");
    }

    [Fact]
    public void Resolves_the_seeder_from_a_scope()
    {
        using var host = BuildDevelopmentHost();
        using var scope = host.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<Seeder>().ShouldNotBeNull();
    }

    [Theory]
    [InlineData("Seed:CompanyId")]
    [InlineData("Seed:EmployeePassword")]
    public void Names_a_missing_seed_setting(string setting) =>
        Should.Throw<InvalidOperationException>(() => DevSeederHost.Build([.. SettingsWithout(setting)]))
            .Message.ShouldContain(setting);

    private static IHost BuildDevelopmentHost() => DevSeederHost.Build(settings);

    private static IEnumerable<string> SettingsWithout(string setting) =>
        settings.Where(argument => !argument.StartsWith($"--{setting}=", StringComparison.Ordinal));
}
