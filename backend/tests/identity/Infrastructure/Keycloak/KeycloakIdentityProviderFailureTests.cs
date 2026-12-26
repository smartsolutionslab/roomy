using System.Net;
using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Application.Ports;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Infrastructure.Keycloak;

public sealed class KeycloakIdentityProviderFailureTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("<html></html>")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"access_token":5}""")]
    [InlineData("""{"access_token":""}""")]
    public async Task A_malformed_token_answer_is_a_provider_error(string body)
    {
        var keycloak = Answering(FakeKeycloak.IsTokenRequest, () => FakeKeycloak.Json(body));
        using var host = new KeycloakAdapterHost(keycloak);

        var result = await host.ProvisionAsync(CancellationToken);

        result.Error.Code.ShouldBe(IdentityProviderErrorCodes.ProviderError);
    }

    [Fact]
    public async Task A_refused_token_request_is_a_provider_error_without_the_answer()
    {
        var keycloak = Answering(
            FakeKeycloak.IsTokenRequest,
            () => new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("admin-secret") });
        using var host = new KeycloakAdapterHost(keycloak);

        var result = await host.ProvisionAsync(CancellationToken);

        result.Error.Code.ShouldBe(IdentityProviderErrorCodes.ProviderError);
        result.Error.Message.ShouldContain("401");
        result.Error.Message.ShouldNotContain("admin-secret");
        keycloak.TokenRequests.ShouldBe(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://keycloak.localhost/admin/realms/roomy/users/not-an-identifier")]
    [InlineData("https://keycloak.localhost/admin/realms/roomy/users/00000000-0000-0000-0000-000000000000")]
    [InlineData("users")]
    public async Task An_unusable_location_is_a_provider_error_and_is_logged(string? location)
    {
        var keycloak = Answering(FakeKeycloak.IsUserCreation, () => Created(location));
        using var host = new KeycloakAdapterHost(keycloak);

        var result = await host.ProvisionAsync(CancellationToken);

        result.Error.Code.ShouldBe(IdentityProviderErrorCodes.ProviderError);
        host.LoggedWarnings().ShouldHaveSingleItem().ShouldNotContain("ada@example.com");
    }

    [Fact]
    public async Task A_relative_location_names_the_new_account()
    {
        var subject = Guid.NewGuid();
        var keycloak = Answering(FakeKeycloak.IsUserCreation, () => Created($"/admin/realms/roomy/users/{subject}"));
        using var host = new KeycloakAdapterHost(keycloak);

        var result = await host.ProvisionAsync(CancellationToken);

        result.Value.Value.ShouldBe(subject);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("""{"id":5,"name":"employee"}""")]
    [InlineData("""{"name":"employee"}""")]
    public async Task A_malformed_role_is_a_provider_error_and_the_new_account_is_removed(string body)
    {
        var keycloak = Answering(FakeKeycloak.IsRoleLookup, () => FakeKeycloak.Json(body));
        using var host = new KeycloakAdapterHost(keycloak);

        var result = await host.ProvisionAsync(CancellationToken);

        result.Error.Code.ShouldBe(IdentityProviderErrorCodes.ProviderError);
        keycloak.DeleteRequests.ShouldBe(1);
    }

    [Fact]
    public async Task An_exception_during_role_assignment_removes_the_account_and_reaches_the_caller()
    {
        var failure = new HttpRequestException("connection reset");
        var keycloak = Answering(FakeKeycloak.IsRoleAssignment, () => throw failure);
        using var host = new KeycloakAdapterHost(keycloak);

        var thrown = await Should.ThrowAsync<HttpRequestException>(() => host.ProvisionAsync(CancellationToken));

        thrown.ShouldBeSameAs(failure);
        keycloak.DeleteRequests.ShouldBe(1);
        host.LoggedWarnings().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_cancelled_role_assignment_still_removes_the_account()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        var keycloak = new FakeKeycloak
        {
            Intercept = async (request, cancellationToken) =>
            {
                if (FakeKeycloak.IsRoleAssignment(request)) await cancellation.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
                return null;
            },
        };
        using var host = new KeycloakAdapterHost(keycloak);

        await Should.ThrowAsync<OperationCanceledException>(() => host.ProvisionAsync(cancellation.Token));

        keycloak.DeleteRequests.ShouldBe(1);
        host.LoggedWarnings().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_failed_cleanup_does_not_hide_the_exception_of_the_role_assignment()
    {
        var failure = new HttpRequestException("connection reset");
        var keycloak = new FakeKeycloak
        {
            Intercept = (request, _) =>
                FakeKeycloak.IsRoleAssignment(request) ? throw failure
                : request.Method == HttpMethod.Delete ? throw new HttpRequestException("connection refused")
                : Task.FromResult<HttpResponseMessage?>(null),
        };
        using var host = new KeycloakAdapterHost(keycloak);

        var thrown = await Should.ThrowAsync<HttpRequestException>(() => host.ProvisionAsync(CancellationToken));

        thrown.ShouldBeSameAs(failure);
        host.LoggedWarnings().ShouldHaveSingleItem();
    }

    private static HttpResponseMessage Created(string? location)
    {
        var created = new HttpResponseMessage(HttpStatusCode.Created);
        if (location is not null) created.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return created;
    }

    private static FakeKeycloak Answering(Func<HttpRequestMessage, bool> matches, Func<HttpResponseMessage> answer) =>
        new() { Intercept = (request, _) => Task.FromResult(matches(request) ? answer() : null) };
}
