using Microsoft.AspNetCore.Hosting;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

internal static class OrganizationTestSettings
{
    public static IWebHostBuilder UseOrganizationSettings(this IWebHostBuilder webHost, string? connectionString = null) =>
        webHost.UseTestSettings("organization", connectionString)
            .UseSetting("Company:Name", "Roomy Test Company")
            .UseSetting("DefaultAdmin:Email", "default-admin@roomy.test")
            .UseSetting("DefaultAdmin:DisplayName", "Default Admin")
            .UseSetting("DefaultAdmin:InitialPassword", "default-admin-password");

    public static IWebHostBuilder UseTestCredentialEncryption(this IWebHostBuilder webHost) =>
        webHost.UseSetting("CredentialEncryption:ActiveKeyId", "test")
            .UseSetting("CredentialEncryption:Keys:test", "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=");
}
