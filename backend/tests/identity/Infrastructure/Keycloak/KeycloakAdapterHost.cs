using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SmartSolutionsLab.Roomy.Identity.Application.Ports;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Identity.Infrastructure;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Infrastructure.Keycloak;

internal sealed class KeycloakAdapterHost : IDisposable
{
    private readonly ServiceProvider services;
    private readonly ILogger<KeycloakIdentityProvider> logger = Substitute.For<ILogger<KeycloakIdentityProvider>>();
    private DateTimeOffset now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    public KeycloakAdapterHost(FakeKeycloak keycloak, string adminUsername = "admin", string adminPassword = "admin-secret")
    {
        var timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(_ => now);

        var registrations = new ServiceCollection();
        registrations.AddSingleton(timeProvider)
            .AddSingleton(logger)
            .ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => keycloak))
            .AddKeycloakIdentityProvider(
                new Uri("https://keycloak.localhost/"),
                new KeycloakAdminOptions { Realm = "roomy", AdminUsername = adminUsername, AdminPassword = adminPassword });
        services = registrations.BuildServiceProvider();
    }

    public void Advance(TimeSpan duration) => now += duration;

    public Task<Result<KeycloakSubjectIdentifier>> ProvisionAsync(CancellationToken cancellationToken) =>
        services.GetRequiredService<IIdentityProviderPort>().ProvisionUserAsync(
            UserIdentifier.New(),
            Email.From("ada@example.com"),
            DisplayName.From("Ada Lovelace"),
            "correct horse",
            Role.Employee,
            cancellationToken);

    public Task<Result> AssignAdministratorRoleAsync(CancellationToken cancellationToken) =>
        services.GetRequiredService<IIdentityProviderPort>().AssignAdministratorRoleAsync(KeycloakSubjectIdentifier.New(), cancellationToken);

    public string[] LoggedWarnings() =>
    [
        .. logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => call.GetArguments())
            .Where(arguments => arguments[0] is LogLevel.Warning)
            .Select(arguments => $"{arguments[2]} {arguments[3]}"),
    ];

    public void Dispose() => services.Dispose();
}
