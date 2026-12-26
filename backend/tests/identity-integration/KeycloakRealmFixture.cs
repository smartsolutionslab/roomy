using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Identity.IntegrationTests;

public sealed class KeycloakRealmFixture : IAsyncLifetime
{
    public const string Realm = "roomy";
    public const string AdminUsername = "admin";
    public const string AdminPassword = "admin-test-only-password";

    private readonly KeycloakAdminTokenCache adminTokens = new(TimeProvider.System);
    private DistributedApplication? application;
    private HttpClient? httpClient;

    public async ValueTask InitializeAsync()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_Identity_KeycloakTestAppHost>();

        application = await builder.BuildAsync();
        await application.StartAsync();

        using var readiness = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var notifications = application.Services.GetRequiredService<ResourceNotificationService>();
        await notifications.WaitForResourceHealthyAsync("keycloak", readiness.Token);

        var endpoint = application.GetEndpoint("keycloak", "http");
        var baseUrl = endpoint.AbsoluteUri.EndsWith('/') ? endpoint.AbsoluteUri : endpoint.AbsoluteUri + "/";
        httpClient = new HttpClient { BaseAddress = new Uri(baseUrl) };
    }

    public KeycloakIdentityProvider CreateProvider() =>
        new(
            Client,
            new KeycloakAdminOptions
            {
                Realm = Realm,
                AdminUsername = AdminUsername,
                AdminPassword = AdminPassword,
            },
            adminTokens,
            TimeProvider.System,
            NullLogger<KeycloakIdentityProvider>.Instance);

    public Task<IReadOnlyList<string>> GetRealmRoleNamesAsync(KeycloakSubjectIdentifier subject, CancellationToken cancellationToken) =>
        AdminClient.GetRealmRoleNamesAsync(subject.Value, cancellationToken);

    public Task<string?> GetUserAttributeAsync(KeycloakSubjectIdentifier subject, string attribute, CancellationToken cancellationToken) =>
        AdminClient.GetUserAttributeAsync(subject.Value, attribute, cancellationToken);

    private HttpClient Client =>
        httpClient ?? throw new InvalidOperationException("The fixture is not initialised.");

    private KeycloakAdminClient AdminClient => new(Client, Realm, AdminUsername, AdminPassword);

    public async ValueTask DisposeAsync()
    {
        httpClient?.Dispose();
        adminTokens.Dispose();
        if (application is not null)
        {
            await application.DisposeAsync();
        }
    }
}
