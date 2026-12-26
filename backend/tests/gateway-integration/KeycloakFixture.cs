using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace SmartSolutionsLab.Roomy.Gateway.IntegrationTests;

public sealed class KeycloakFixture : IAsyncLifetime
{
    public const string ClientSecret = "bff-test-only-secret";

    private const string AdminUsername = "admin";
    private const string AdminPassword = "admin-test-only-password";
    private static readonly TimeSpan startTimeout = TimeSpan.FromMinutes(5);

    private DistributedApplication? application;
    private HttpClient? httpClient;

    public Uri BaseAddress => Client.BaseAddress!;

    private HttpClient Client => httpClient ?? throw new InvalidOperationException("The fixture is not initialised.");

    public async ValueTask InitializeAsync()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Roomy_Identity_KeycloakTestAppHost>();
        builder.CreateResourceBuilder<ContainerResource>("keycloak").WithEnvironment("ROOMY_BFF_CLIENT_SECRET", ClientSecret);
        application = await builder.BuildAsync();

        using var timeout = new CancellationTokenSource(startTimeout);
        try
        {
            await application.StartAsync(timeout.Token);
            await application.Services.GetRequiredService<ResourceNotificationService>()
                .WaitForResourceHealthyAsync("keycloak", timeout.Token);
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            throw new InvalidOperationException(
                $"Keycloak did not start within {startTimeout.TotalMinutes} minutes. These tests need a running Docker engine.",
                exception);
        }

        httpClient = new HttpClient { BaseAddress = application.GetEndpoint("keycloak", "http") };
    }

    public async Task<KeycloakUser> CreateUserAsync(params string[] roles)
    {
        var user = new KeycloakUser($"user-{Guid.NewGuid():N}@roomy.test", Guid.NewGuid().ToString("N"));
        var token = await AcquireAdminTokenAsync();

        using var created = await SendAsAdminAsync(HttpMethod.Post, "users", token, new
        {
            username = user.Username,
            email = user.Username,
            enabled = true,
            credentials = new[] { new { type = "password", value = user.Password, temporary = false } },
        });

        var assignedRoles = new JsonArray();
        foreach (var role in roles)
        {
            using var found = await SendAsAdminAsync(HttpMethod.Get, $"roles/{role}", token);
            assignedRoles.Add(await found.Content.ReadFromJsonAsync<JsonNode>(TestContext.Current.CancellationToken));
        }

        var identifier = created.Headers.Location!.Segments[^1];
        using var assigned = await SendAsAdminAsync(
            HttpMethod.Post, $"users/{identifier}/role-mappings/realm", token, assignedRoles);

        return user;
    }

    public async Task<HttpStatusCode> RefreshAsync(string refreshToken)
    {
        using var grant = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = "roomy-bff",
            ["client_secret"] = ClientSecret,
            ["refresh_token"] = refreshToken,
        });

        using var response = await Client.PostAsync(
            "realms/roomy/protocol/openid-connect/token", grant, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> SendAsAdminAsync(HttpMethod method, string path, string token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"admin/realms/roomy/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = body is null ? null : JsonContent.Create(body);

        var response = await Client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.EnsureSuccessStatusCode();
    }

    private async Task<string> AcquireAdminTokenAsync()
    {
        using var credentials = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "admin-cli",
            ["username"] = AdminUsername,
            ["password"] = AdminPassword,
        });

        using var response = await Client.PostAsync(
            "realms/master/protocol/openid-connect/token", credentials, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<JsonNode>(TestContext.Current.CancellationToken);
        return payload!["access_token"]!.GetValue<string>();
    }

    public async ValueTask DisposeAsync()
    {
        httpClient?.Dispose();
        if (application is not null)
        {
            await application.DisposeAsync();
        }
    }
}
