using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Infrastructure.Keycloak;

internal sealed class FakeKeycloak : HttpMessageHandler
{
    private readonly ConcurrentQueue<string> requests = new();
    private readonly ConcurrentDictionary<string, bool> revokedTokens = new();
    private int issuedTokens;

    public int TokenLifetimeInSeconds { get; init; } = 60;

    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage?>> Intercept { get; set; } =
        (_, _) => Task.FromResult<HttpResponseMessage?>(null);

    public IReadOnlyCollection<string> Requests => requests;

    public int TokenRequests => Requests.Count(request => request.EndsWith("/token", StringComparison.Ordinal));

    public int DeleteRequests => Requests.Count(request => request.StartsWith("DELETE", StringComparison.Ordinal));

    public void RevokeIssuedTokens()
    {
        for (var number = 1; number <= issuedTokens; number++)
        {
            revokedTokens[$"admin-token-{number}"] = true;
        }
    }

    public static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static bool IsTokenRequest(HttpRequestMessage request) => PathOf(request).EndsWith("/token", StringComparison.Ordinal);

    public static bool IsUserCreation(HttpRequestMessage request) => PathOf(request).EndsWith("/users", StringComparison.Ordinal);

    public static bool IsRoleLookup(HttpRequestMessage request) => PathOf(request).Contains("/roles/", StringComparison.Ordinal);

    public static bool IsRoleAssignment(HttpRequestMessage request) => PathOf(request).EndsWith("/role-mappings/realm", StringComparison.Ordinal);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        requests.Enqueue($"{request.Method} {PathOf(request)}");

        if (await Intercept(request, cancellationToken) is { } intercepted) return intercepted;

        if (IsTokenRequest(request))
        {
            var token = $"admin-token-{Interlocked.Increment(ref issuedTokens)}";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = token, expires_in = TokenLifetimeInSeconds }),
            };
        }

        if (revokedTokens.ContainsKey(request.Headers.Authorization!.Parameter!)) return new HttpResponseMessage(HttpStatusCode.Unauthorized);

        if (IsUserCreation(request))
        {
            var created = new HttpResponseMessage(HttpStatusCode.Created);
            created.Headers.Location = new Uri($"{request.RequestUri}/{Guid.NewGuid()}");
            return created;
        }

        if (IsRoleLookup(request)) return Json($$"""{"id":"{{Guid.NewGuid()}}","name":"{{PathOf(request).Split('/')[^1]}}"}""");

        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    private static string PathOf(HttpRequestMessage request) => request.RequestUri!.AbsolutePath;
}
