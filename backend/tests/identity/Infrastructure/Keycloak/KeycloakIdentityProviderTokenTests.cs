using System.Net;
using Shouldly;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Infrastructure.Keycloak;

public sealed class KeycloakIdentityProviderTokenTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task One_token_serves_every_call_within_its_lifetime()
    {
        var keycloak = new FakeKeycloak();
        using var host = new KeycloakAdapterHost(keycloak);

        (await host.ProvisionAsync(CancellationToken)).IsSuccess.ShouldBeTrue();
        (await host.ProvisionAsync(CancellationToken)).IsSuccess.ShouldBeTrue();
        (await host.AssignAdministratorRoleAsync(CancellationToken)).IsSuccess.ShouldBeTrue();

        keycloak.TokenRequests.ShouldBe(1);
    }

    [Fact]
    public async Task Parallel_calls_share_one_token_request()
    {
        var tokenRequested = new TaskCompletionSource();
        var keycloak = new FakeKeycloak
        {
            Intercept = async (request, _) =>
            {
                if (FakeKeycloak.IsTokenRequest(request)) await tokenRequested.Task;
                return null;
            },
        };
        using var host = new KeycloakAdapterHost(keycloak);

        var calls = Enumerable.Range(0, 5).Select(_ => host.ProvisionAsync(CancellationToken)).ToList();
        tokenRequested.SetResult();
        var results = await Task.WhenAll(calls);

        results.ShouldAllBe(result => result.IsSuccess);
        keycloak.TokenRequests.ShouldBe(1);
    }

    [Theory]
    [InlineData(49, 1)]
    [InlineData(50, 2)]
    public async Task A_token_is_replaced_ten_seconds_before_it_expires(int elapsedSeconds, int expectedTokenRequests)
    {
        var keycloak = new FakeKeycloak { TokenLifetimeInSeconds = 60 };
        using var host = new KeycloakAdapterHost(keycloak);
        await host.AssignAdministratorRoleAsync(CancellationToken);

        host.Advance(TimeSpan.FromSeconds(elapsedSeconds));
        await host.AssignAdministratorRoleAsync(CancellationToken);

        keycloak.TokenRequests.ShouldBe(expectedTokenRequests);
    }

    [Fact]
    public async Task A_rejected_token_is_replaced_and_the_request_is_repeated_once()
    {
        var keycloak = new FakeKeycloak();
        using var host = new KeycloakAdapterHost(keycloak);
        (await host.ProvisionAsync(CancellationToken)).IsSuccess.ShouldBeTrue();
        var requestsBefore = keycloak.Requests.Count;

        keycloak.RevokeIssuedTokens();
        var result = await host.ProvisionAsync(CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        keycloak.TokenRequests.ShouldBe(2);
        keycloak.Requests.Skip(requestsBefore).Take(3).ShouldBe(
        [
            "POST /admin/realms/roomy/users",
            "POST /realms/master/protocol/openid-connect/token",
            "POST /admin/realms/roomy/users",
        ]);
    }

    [Fact]
    public async Task A_request_that_stays_unauthorized_is_a_provider_error_after_one_repetition()
    {
        var keycloak = new FakeKeycloak
        {
            Intercept = (request, _) => Task.FromResult(
                FakeKeycloak.IsTokenRequest(request) ? null : new HttpResponseMessage(HttpStatusCode.Unauthorized)),
        };
        using var host = new KeycloakAdapterHost(keycloak);

        var result = await host.ProvisionAsync(CancellationToken);

        result.Error.Code.ShouldBe("provider_error");
        result.Error.Message.ShouldContain("401");
        keycloak.TokenRequests.ShouldBe(2);
        keycloak.Requests.Count(request => request.EndsWith("/users", StringComparison.Ordinal)).ShouldBe(2);
    }

    [Theory]
    [InlineData(" ", "admin-secret")]
    [InlineData("admin", "")]
    public void Blank_admin_credentials_are_rejected_at_registration(string username, string password) =>
        Should.Throw<ArgumentException>(() => new KeycloakAdapterHost(new FakeKeycloak(), username, password));
}
