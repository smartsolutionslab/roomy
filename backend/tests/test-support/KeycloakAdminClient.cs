using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace SmartSolutionsLab.Roomy.TestSupport;

public sealed class KeycloakAdminClient(HttpClient httpClient, string realm, string adminUsername, string adminPassword)
{
    public async Task<IReadOnlyList<string>> GetRealmRoleNamesAsync(Guid userId, CancellationToken cancellationToken)
    {
        var adminToken = await AcquireAdminTokenAsync(cancellationToken);

        using var response = await GetAsync(adminToken, $"users/{userId}/role-mappings/realm", cancellationToken);
        response.EnsureSuccessStatusCode();

        var roles = await response.Content.ReadFromJsonAsync<JsonArray>(cancellationToken) ?? [];
        return roles
            .Select(role => role?["name"]?.GetValue<string>())
            .OfType<string>()
            .ToList();
    }

    public async Task<string?> GetUserAttributeAsync(Guid userId, string attribute, CancellationToken cancellationToken)
    {
        var adminToken = await AcquireAdminTokenAsync(cancellationToken);

        using var response = await GetAsync(adminToken, $"users/{userId}", cancellationToken);
        response.EnsureSuccessStatusCode();

        var user = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken);
        return user?["attributes"]?[attribute]?[0]?.GetValue<string>();
    }

    public async Task<bool> UserExistsAsync(string email, CancellationToken cancellationToken)
    {
        var adminToken = await AcquireAdminTokenAsync(cancellationToken);

        using var response = await GetAsync(adminToken, $"users?exact=true&email={Uri.EscapeDataString(email)}", cancellationToken);
        if (!response.IsSuccessStatusCode) return false;

        var users = await response.Content.ReadFromJsonAsync<JsonArray>(cancellationToken) ?? [];
        return users.Count > 0;
    }

    public async Task CreateUserAsync(string email, CancellationToken cancellationToken)
    {
        var adminToken = await AcquireAdminTokenAsync(cancellationToken);
        var user = JsonContent.Create(new { username = email, email, enabled = true });

        using var response = await SendAsync(adminToken, HttpMethod.Post, "users", user, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task ClearRequiredActionsAsync(string username, CancellationToken cancellationToken)
    {
        var adminToken = await AcquireAdminTokenAsync(cancellationToken);

        using var lookupResponse = await GetAsync(adminToken, $"users?exact=true&username={Uri.EscapeDataString(username)}", cancellationToken);
        if (!lookupResponse.IsSuccessStatusCode) return;

        var users = await lookupResponse.Content.ReadFromJsonAsync<JsonArray>(cancellationToken) ?? [];
        if (users.FirstOrDefault() is not JsonObject brief) return;

        var userId = brief["id"]!.GetValue<string>();

        using var fetchResponse = await GetAsync(adminToken, $"users/{userId}", cancellationToken);
        if (await fetchResponse.Content.ReadFromJsonAsync<JsonObject>(cancellationToken) is not { } user) return;

        user["requiredActions"] = new JsonArray();
        user["emailVerified"] = true;
        user["lastName"] ??= "Test";

        using var _ = await PutAsync(adminToken, $"users/{userId}", user, cancellationToken);
    }

    public async Task EnableDirectAccessGrantsAsync(string clientName, CancellationToken cancellationToken)
    {
        var adminToken = await AcquireAdminTokenAsync(cancellationToken);

        using var lookupResponse = await GetAsync(adminToken, $"clients?clientId={clientName}", cancellationToken);
        lookupResponse.EnsureSuccessStatusCode();

        var clients = await lookupResponse.Content.ReadFromJsonAsync<JsonArray>(cancellationToken) ?? [];
        var client = clients.FirstOrDefault()
            ?? throw new InvalidOperationException($"The {clientName} client was not found in the realm.");
        client["directAccessGrantsEnabled"] = true;

        using var updateResponse = await PutAsync(adminToken, $"clients/{client["id"]!.GetValue<string>()}", client, cancellationToken);
        updateResponse.EnsureSuccessStatusCode();
    }

    private Task<HttpResponseMessage> GetAsync(string adminToken, string realmPath, CancellationToken cancellationToken) =>
        SendAsync(adminToken, HttpMethod.Get, realmPath, content: null, cancellationToken);

    private Task<HttpResponseMessage> PutAsync(string adminToken, string realmPath, JsonNode body, CancellationToken cancellationToken) =>
        SendAsync(adminToken, HttpMethod.Put, realmPath, JsonContent.Create(body), cancellationToken);

    private async Task<HttpResponseMessage> SendAsync(string adminToken, HttpMethod method, string realmPath, HttpContent? content, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, $"admin/realms/{realm}/{realmPath}")
        {
            Content = content,
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        return await httpClient.SendAsync(request, cancellationToken);
    }

    private async Task<string> AcquireAdminTokenAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "realms/master/protocol/openid-connect/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = "admin-cli",
                ["username"] = adminUsername,
                ["password"] = adminPassword,
            }),
        };

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<JsonNode>(cancellationToken);
        return payload?["access_token"]?.GetValue<string>() ?? throw new InvalidOperationException("Keycloak returned no admin token.");
    }
}
