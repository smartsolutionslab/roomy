using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using SmartSolutionsLab.Roomy.Gateway.Authentication;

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

    [Fact]
    public async Task Signing_out_leads_to_the_end_session_page_of_keycloak_for_this_client()
    {
        var response = await AnonymousClient().PostAsync("/bff/logout", content: null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = response.Headers.Location.ShouldNotBeNull();
        location.GetLeftPart(UriPartial.Path).ShouldBe(GatewayApplicationFactory.EndSessionEndpoint);
        var parameters = QueryHelpers.ParseQuery(location.Query);
        parameters["client_id"].ToString().ShouldBe("roomy-bff");
        parameters["post_logout_redirect_uri"].ToString().ShouldEndWith("/signout-callback-oidc");
        parameters.ShouldNotContainKey("id_token_hint");
    }

    [Theory]
    [InlineData("/bff/logout", "/")]
    [InlineData("/bff/logout?returnUrl=/goodbye", "/goodbye")]
    [InlineData("/bff/logout?returnUrl=//evil.example", "/")]
    public async Task Signing_out_remembers_only_a_safe_return_url(string path, string expected)
    {
        var response = await AnonymousClient().PostAsync(path, content: null, TestContext.Current.CancellationToken);

        var state = QueryHelpers.ParseQuery(response.Headers.Location.ShouldNotBeNull().Query)["state"].ToString();
        var options = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(BffAuthenticationExtensions.OidcScheme);
        options.StateDataFormat.Unprotect(state).ShouldNotBeNull().RedirectUri.ShouldBe(expected);
    }

    private HttpClient AnonymousClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
}
