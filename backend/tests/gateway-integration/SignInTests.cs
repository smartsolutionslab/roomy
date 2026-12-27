using System.Net;
using System.Text.Json;
using Shouldly;

namespace SmartSolutionsLab.Roomy.Gateway.IntegrationTests;

public sealed class SignInTests : IClassFixture<KeycloakFixture>, IDisposable
{
    private const string SessionCookie = "__Host-roomy.bff";

    private readonly KeycloakFixture keycloak;
    private readonly GatewayHost gateway;
    private readonly Browser browser;

    public SignInTests(KeycloakFixture keycloak)
    {
        this.keycloak = keycloak;
        gateway = new GatewayHost(keycloak.BaseAddress);
        browser = new Browser(gateway.Server.CreateHandler());
    }

    [Fact]
    public async Task Without_a_session_the_current_user_is_unauthorized()
    {
        var answer = await browser.OpenAsync("/bff/user");

        answer.Status.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Signing_in_sets_a_host_only_session_cookie_that_scripts_cannot_read()
    {
        var callback = await SignInAsync(await keycloak.CreateUserAsync("employee"));

        var attributes = SessionCookieOf(callback).Split("; ")[1..];
        attributes.ShouldBe(["path=/", "secure", "samesite=lax", "httponly"], ignoreOrder: true);
    }

    [Theory]
    [InlineData(new[] { "employee" }, new[] { "employee" })]
    [InlineData(new[] { "employee", "administrator" }, new[] { "administrator", "employee" })]
    public async Task The_current_user_has_the_name_and_the_flat_realm_roles(string[] assigned, string[] expected)
    {
        var user = await keycloak.CreateUserAsync(assigned);
        await SignInAsync(user);

        var answer = await browser.OpenAsync("/bff/user");

        answer.Status.ShouldBe(HttpStatusCode.OK);
        using var currentUser = JsonDocument.Parse(answer.Body);
        currentUser.RootElement.EnumerateObject().Select(property => property.Name).ShouldBe(["name", "roles"]);
        currentUser.RootElement.GetProperty("name").GetString().ShouldBe(user.Username);
        currentUser.RootElement.GetProperty("roles").EnumerateArray()
            .Select(role => role.GetString())
            .Where(role => role is "employee" or "administrator")
            .ShouldBe(expected, ignoreOrder: true);
    }

    [Theory]
    [InlineData("/attendance/reserve?date=2026-12-28", "/attendance/reserve?date=2026-12-28")]
    [InlineData("//evil.example", "/")]
    public async Task Signing_in_leads_to_the_return_url_only_within_the_own_origin(string returnUrl, string expected)
    {
        var callback = await SignInAsync(await keycloak.CreateUserAsync("employee"), returnUrl);

        callback.RedirectsTo.ShouldBe(new Uri(GatewayHost.PublicAddress, expected));
    }

    [Fact]
    public async Task No_answer_of_the_gateway_contains_a_token()
    {
        await SignInAsync(await keycloak.CreateUserAsync("employee"));
        await browser.OpenAsync("/bff/user");

        var tokens = gateway.IssuedTokens.ShouldHaveSingleItem();
        var answers = VisibleTextOf(browser.GatewayPages);
        answers.ShouldNotContain(tokens.AccessToken);
        answers.ShouldNotContain(tokens.RefreshToken);
        answers.ShouldNotContain(tokens.IdToken);
    }

    [Fact]
    public async Task Signing_out_removes_the_session_cookie_and_the_session_behind_it()
    {
        var callback = await SignInAsync(await keycloak.CreateUserAsync("employee"));
        using var thief = new Browser(gateway.Server.CreateHandler());
        thief.TakeCookie(SessionCookieOf(callback));
        (await thief.OpenAsync("/bff/user")).Status.ShouldBe(HttpStatusCode.OK);

        var signOut = await browser.PostAsync("/bff/logout");

        SessionCookieOf(signOut).ShouldStartWith($"{SessionCookie}=; expires=Thu, 01 Jan 1970");
        (await browser.OpenAsync("/bff/user")).Status.ShouldBe(HttpStatusCode.Unauthorized);
        (await thief.OpenAsync("/bff/user")).Status.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Signing_out_leads_through_the_end_session_page_of_keycloak_back_to_the_gateway()
    {
        await SignInAsync(await keycloak.CreateUserAsync("employee"));

        var signOut = await browser.PostAsync("/bff/logout?returnUrl=/goodbye");
        var endSession = await browser.OpenAsync(signOut.RedirectsTo.ShouldNotBeNull());
        var signedOut = await browser.OpenAsync(endSession.RedirectsTo.ShouldNotBeNull());

        signOut.RedirectsTo.GetLeftPart(UriPartial.Path)
            .ShouldBe(new Uri(keycloak.BaseAddress, "/realms/roomy/protocol/openid-connect/logout").AbsoluteUri);
        signedOut.Address.GetLeftPart(UriPartial.Path)
            .ShouldBe(new Uri(GatewayHost.PublicAddress, "/signout-callback-oidc").AbsoluteUri);
        signedOut.RedirectsTo.ShouldBe(new Uri(GatewayHost.PublicAddress, "/goodbye"));

        var tokens = gateway.IssuedTokens.ShouldHaveSingleItem();
        var answers = VisibleTextOf(browser.GatewayPages);
        answers.ShouldNotContain(tokens.AccessToken);
        answers.ShouldNotContain(tokens.RefreshToken);
    }

    [Fact]
    public async Task After_signing_out_keycloak_refuses_the_refresh_token()
    {
        await SignInAsync(await keycloak.CreateUserAsync("employee"));
        var refreshToken = gateway.IssuedTokens.ShouldHaveSingleItem().RefreshToken;
        (await keycloak.RefreshAsync(refreshToken)).ShouldBe(HttpStatusCode.OK);

        await SignOutAsync();

        (await keycloak.RefreshAsync(refreshToken)).ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task After_signing_out_the_sign_in_asks_for_the_password_again()
    {
        await SignInAsync(await keycloak.CreateUserAsync("employee"));

        await SignOutAsync();

        (await OpenSignInPageAsync("/")).Body.ShouldContain("name=\"password\"");
    }

    [Fact]
    public async Task Losing_only_the_gateway_session_does_not_cost_a_password()
    {
        await SignInAsync(await keycloak.CreateUserAsync("employee"));
        await LoseTheGatewaySessionAsync();

        var result = await OpenSignInPageAsync("/");
        result.Body.ShouldNotContain("name=\"password\"");
        await browser.SubmitAsync(result);

        (await browser.OpenAsync("/bff/user")).Status.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Signing_out_after_losing_the_gateway_session_ends_the_keycloak_session_once_confirmed()
    {
        await SignInAsync(await keycloak.CreateUserAsync("employee"));
        await LoseTheGatewaySessionAsync();

        var signOut = await browser.PostAsync("/bff/logout?returnUrl=/goodbye");
        var confirmation = await browser.OpenAsync(signOut.RedirectsTo.ShouldNotBeNull());
        var confirmed = await browser.SubmitAsync(confirmation, ("confirmLogout", "Logout"));
        var signedOut = await browser.OpenAsync(confirmed.RedirectsTo.ShouldNotBeNull(confirmed.Body));

        signedOut.RedirectsTo.ShouldBe(new Uri(GatewayHost.PublicAddress, "/goodbye"));
        (await OpenSignInPageAsync("/")).Body.ShouldContain("name=\"password\"");
    }

    private async Task LoseTheGatewaySessionAsync()
    {
        browser.TakeCookie($"{SessionCookie}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/; secure");
        (await browser.OpenAsync("/bff/user")).Status.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task SignOutAsync()
    {
        var signOut = await browser.PostAsync("/bff/logout");
        var endSession = await browser.OpenAsync(signOut.RedirectsTo.ShouldNotBeNull());
        endSession.RedirectsTo.ShouldNotBeNull().AbsolutePath.ShouldBe("/signout-callback-oidc");
    }

    private async Task<Page> SignInAsync(KeycloakUser user, string returnUrl = "/")
    {
        var signInPage = await OpenSignInPageAsync(returnUrl);
        var result = await browser.SubmitAsync(signInPage, ("username", user.Username), ("password", user.Password));

        var callback = await browser.SubmitAsync(result);
        callback.Status.ShouldBe(HttpStatusCode.Redirect, $"{result.Body}\n{callback.Body}");
        return callback;
    }

    private async Task<Page> OpenSignInPageAsync(string returnUrl)
    {
        var challenge = await browser.OpenAsync($"/bff/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
        var signInPage = await browser.OpenAsync(challenge.RedirectsTo.ShouldNotBeNull());
        signInPage.Status.ShouldBe(HttpStatusCode.OK, $"{signInPage.Address}\n{signInPage.Body}");
        return signInPage;
    }

    private static string SessionCookieOf(Page page) =>
        page.SetCookies.Where(cookie => cookie.StartsWith($"{SessionCookie}=", StringComparison.Ordinal)).ShouldHaveSingleItem();

    private static string VisibleTextOf(IEnumerable<Page> pages) =>
        string.Join('\n', pages.Select(page => $"{page.Address}\n{page.Headers}\n{page.Body}"));

    public void Dispose()
    {
        browser.Dispose();
        gateway.Dispose();
    }
}
