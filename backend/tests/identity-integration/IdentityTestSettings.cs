using Microsoft.AspNetCore.Hosting;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Identity.IntegrationTests;

internal static class IdentityTestSettings
{
    public static IWebHostBuilder UseIdentitySettings(this IWebHostBuilder webHost, string? connectionString = null) =>
        webHost.UseTestSettings("identity", connectionString)
            .UseSetting("Keycloak:AdminUsername", "admin")
            .UseSetting("Keycloak:AdminPassword", "admin");
}
