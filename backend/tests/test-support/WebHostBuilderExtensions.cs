using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace SmartSolutionsLab.Roomy.TestSupport;

public static class WebHostBuilderExtensions
{
    public static IWebHostBuilder UseTestSettings(this IWebHostBuilder webHost, string database, string? connectionString = null) =>
        webHost.UseSetting($"ConnectionStrings:{database}", connectionString ?? $"Host=localhost;Database={database};Username=ci;Password=ci")
            .UseSetting("ConnectionStrings:rabbitmq", "amqp://guest:guest@localhost:5672")
            .UseSetting("Keycloak:BaseAddress", "http://keycloak.localhost")
            .UseSetting("Keycloak:Realm", "roomy");

    public static IWebHostBuilder WithoutHostedServices(this IWebHostBuilder webHost) =>
        webHost.ConfigureTestServices(services => services.RemoveAll<IHostedService>());

    public static IWebHostBuilder WithTestAuthentication(this IWebHostBuilder webHost) =>
        webHost.ConfigureTestServices(services => services
            .AddAuthentication(TestAuthHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { }));
}
