using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.TestSupport;

// One stack for all test classes of this assembly: starting it takes minutes.
[assembly: AssemblyFixture(typeof(SmartSolutionsLab.Roomy.Saga.E2ETests.SagaStackFixture))]

namespace SmartSolutionsLab.Roomy.Saga.E2ETests;

public sealed class SagaStackFixture : IAsyncLifetime
{
    private const string Realm = "roomy";
    private const string BffClientId = "roomy-bff";
    private const string BffClientSecret = "saga-test-only-bff-secret";
    private const string MasterAdminUsername = "admin";
    private const string MasterAdminPassword = "admin-test-only-password";

    public const string AdminEmail = "admin@roomy.local";
    public const string AdminPassword = "DevAdmin.23456";

    private DistributedApplication? application;
    private HttpClient? keycloak;
    private string organizationConnectionString = string.Empty;

    public HttpClient Organization { get; private set; } = new();

    public HttpClient Attendance { get; private set; } = new();

    public async ValueTask InitializeAsync()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_Saga_TestAppHost>();
        application = await builder.BuildAsync();
        await application.StartAsync();

        using var readiness = new CancellationTokenSource(TimeSpan.FromMinutes(8));
        var notifications = application.Services.GetRequiredService<ResourceNotificationService>();
        await WaitUntilServingAsync(notifications, "organization-api", readiness.Token);
        await WaitUntilServingAsync(notifications, "identity-api", readiness.Token);
        await WaitUntilServingAsync(notifications, "attendance-api", readiness.Token);

        Organization = new HttpClient { BaseAddress = Endpoint("organization-api") };
        Attendance = new HttpClient { BaseAddress = Endpoint("attendance-api") };
        keycloak = new HttpClient { BaseAddress = Endpoint("keycloak") };
        organizationConnectionString = await application.GetConnectionStringAsync("organization", readiness.Token)
            ?? throw new InvalidOperationException("No organization connection string.");

        await KeycloakAdmin.EnableDirectAccessGrantsAsync(BffClientId, readiness.Token);
        await WaitForSeededAdministratorAsync(TestContext.Current.CancellationToken);
    }

    public async Task<string> AcquireUserTokenAsync(string username, string password, CancellationToken cancellationToken)
    {
        var lastError = "(none)";
        for (var attempt = 1; ; attempt++)
        {
            await KeycloakAdmin.ClearRequiredActionsAsync(username, cancellationToken);
            var (token, error) = await RequestUserTokenAsync(username, password, cancellationToken);
            if (token is not null) return token;

            lastError = error;
            if (attempt >= 30) throw new InvalidOperationException($"Could not acquire a token for '{username}' after retries. Last response: {lastError}");

            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }
    }

    public async Task<bool> CanAuthenticateAsync(string username, string password, CancellationToken cancellationToken)
    {
        await KeycloakAdmin.ClearRequiredActionsAsync(username, cancellationToken);
        return (await RequestUserTokenAsync(username, password, cancellationToken)).Token is not null;
    }

    public Task CreateKeycloakAccountAsync(string email, CancellationToken cancellationToken) =>
        KeycloakAdmin.CreateUserAsync(email, cancellationToken);

    public async Task<Employee> WaitForTerminalStateAsync(Guid employeeId, string email, CancellationToken cancellationToken)
    {
        var deadlineAt = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(2);
        while (DateTimeOffset.UtcNow < deadlineAt)
        {
            await using var context = CreateOrganizationContext();
            var employee = await new EmployeeRepository(context)
                .GetByIdentifierAsync(EmployeeIdentifier.From(employeeId), cancellationToken);

            if (employee.IsSuccess && employee.Value.State != ProvisioningState.Provisioning) return employee.Value;

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        var keycloakUserExists = await KeycloakAdmin.UserExistsAsync(email, cancellationToken);
        throw new InvalidOperationException(
            $"Employee {employeeId} stayed Provisioning. Keycloak account for '{email}' exists: {keycloakUserExists} "
            + "(true => identity consumed EmployeeHired and provisioned, so the ack did not reach organization; "
            + "false => EmployeeHired did not reach identity).");
    }

    public async Task WaitForAttendanceDirectoryAsync(Guid employeeId, string displayName, CancellationToken cancellationToken)
    {
        var token = await AcquireUserTokenAsync(AdminEmail, AdminPassword, cancellationToken);
        var deadlineAt = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(2);
        var lastResponse = "(none)";
        while (DateTimeOffset.UtcNow < deadlineAt)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get, $"reservations/employees?q={Uri.EscapeDataString(displayName)}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await Attendance.SendAsync(request, cancellationToken);
            lastResponse = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var items = JsonNode.Parse(lastResponse)?["items"]?.AsArray() ?? [];
                if (items.Any(item => item?["employeeId"]?.GetValue<string>() == employeeId.ToString()))
                {
                    return;
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        throw new InvalidOperationException(
            $"Employee {employeeId} never appeared in the attendance directory — the attendance service did not "
            + $"receive EmployeeHired (the per-service-queue fan-out, #189). Last response: {lastResponse}");
    }

    public async Task WaitForBookableRoomAsync(Guid roomId, CancellationToken cancellationToken)
    {
        var token = await AcquireUserTokenAsync(AdminEmail, AdminPassword, cancellationToken);
        var deadlineAt = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(2);
        var lastResponse = "(none)";
        while (DateTimeOffset.UtcNow < deadlineAt)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "rooms");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await Attendance.SendAsync(request, cancellationToken);
            lastResponse = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode && lastResponse.Contains(roomId.ToString(), StringComparison.Ordinal)) return;

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        throw new InvalidOperationException(
            $"Room {roomId} never became bookable: attendance did not receive the room, or it belongs to a company other than "
            + $"'Attendance:CompanyId'. Last response: {lastResponse}");
    }

    private static async Task WaitUntilServingAsync(ResourceNotificationService notifications, string resource, CancellationToken cancellationToken)
    {
        try
        {
            await notifications.WaitForResourceHealthyAsync(resource, cancellationToken);
        }
        catch (OperationCanceledException exception)
        {
            var lastState = notifications.TryGetCurrentState(resource, out var current)
                ? $"{current.Snapshot.State?.Text}, health checks: "
                  + string.Join("; ", current.Snapshot.HealthReports.Select(report => $"{report.Name} = {report.Status} {report.Description}"))
                : "(never reported)";
            throw new InvalidOperationException(
                $"'{resource}' never answered over HTTP. It does so only after Wolverine has declared its queues and "
                + $"registered its consumers, so look for a failed start in its log. Last state: {lastState}", exception);
        }
    }

    private async Task WaitForSeededAdministratorAsync(CancellationToken cancellationToken)
    {
        var deadlineAt = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(3);
        var lastState = "not hired";
        while (DateTimeOffset.UtcNow < deadlineAt)
        {
            await using var context = CreateOrganizationContext();
            var administrator = await new EmployeeRepository(context).GetByWorkEmailAsync(WorkEmail.From(AdminEmail), cancellationToken);

            if (administrator.IsSuccess)
            {
                if (administrator.Value.State == ProvisioningState.Active) return;

                lastState = $"{administrator.Value.State} {administrator.Value.FailureReason}";
                if (administrator.Value.State == ProvisioningState.Failed) break;
            }

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        var keycloakUserExists = await KeycloakAdmin.UserExistsAsync(AdminEmail, cancellationToken);
        throw new InvalidOperationException(
            $"The seeded administrator '{AdminEmail}' never became Active, so the hire did not complete its round trip through "
            + $"the broker. Last state: {lastState}. Keycloak account exists: {keycloakUserExists}.");
    }

    private async Task<(string? Token, string Error)> RequestUserTokenAsync(string username, string password, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"realms/{Realm}/protocol/openid-connect/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = BffClientId,
                ["client_secret"] = BffClientSecret,
                ["username"] = username,
                ["password"] = password,
            }),
        };

        using var response = await Keycloak.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode) return (null, $"{(int)response.StatusCode} {body}");

        var payload = JsonNode.Parse(body);
        return (payload?["access_token"]?.GetValue<string>(), body);
    }

    private OrganizationDbContext CreateOrganizationContext() =>
        new(new DbContextOptionsBuilder<OrganizationDbContext>().UseNpgsql(organizationConnectionString).Options);

    private Uri Endpoint(string resource)
    {
        var endpoint = application!.GetEndpoint(resource, "http");
        var url = endpoint.AbsoluteUri.EndsWith('/') ? endpoint.AbsoluteUri : endpoint.AbsoluteUri + "/";
        return new Uri(url);
    }

    private KeycloakAdminClient KeycloakAdmin => new(Keycloak, Realm, MasterAdminUsername, MasterAdminPassword);

    private HttpClient Keycloak => keycloak ?? throw new InvalidOperationException("The fixture is not initialised.");

    public async ValueTask DisposeAsync()
    {
        Organization.Dispose();
        Attendance.Dispose();
        keycloak?.Dispose();
        if (application is not null)
        {
            await application.DisposeAsync();
        }
    }
}
