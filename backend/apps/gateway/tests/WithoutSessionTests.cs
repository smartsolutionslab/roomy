using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace SmartSolutionsLab.Roomy.Gateway.Tests;

public sealed class WithoutSessionTests(GatewayApplicationFactory factory) : IClassFixture<GatewayApplicationFactory>
{
    [Theory]
    [InlineData("/account/me")]
    [InlineData("/admin/users")]
    [InlineData("/offices")]
    [InlineData("/employees")]
    [InlineData("/reservations")]
    [InlineData("/occupancy")]
    [InlineData("/rooms")]
    public async Task An_api_request_is_answered_with_401_and_not_redirected(string path)
    {
        var response = await AnonymousClient().GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Fact]
    public async Task Signing_in_leads_to_keycloak()
    {
        var response = await AnonymousClient().GetAsync("/bff/login", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldStartWith(GatewayApplicationFactory.AuthorizationEndpoint);
    }

    [Theory]
    [InlineData("/bff/logout", "/")]
    [InlineData("/bff/logout?returnUrl=/goodbye", "/goodbye")]
    [InlineData("/bff/logout?returnUrl=//evil.example", "/")]
    public async Task Signing_out_leads_to_the_safe_return_url(string path, string expected)
    {
        var response = await AnonymousClient().PostAsync(path, content: null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe(expected);
    }

    private HttpClient AnonymousClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
}
