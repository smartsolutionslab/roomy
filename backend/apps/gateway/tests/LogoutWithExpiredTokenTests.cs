using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using SmartSolutionsLab.Roomy.Gateway.Authentication;

namespace SmartSolutionsLab.Roomy.Gateway.Tests;

public sealed class LogoutWithExpiredTokenTests(GatewayApplicationFactory factory) : IClassFixture<GatewayApplicationFactory>
{
    // The claim in which the cookie handler keeps the key of a session store entry.
    private const string SessionKeyClaim = "Microsoft.AspNetCore.Authentication.Cookies-SessionId";

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task Logout_works_when_keycloak_does_not_renew_the_expired_token(HttpStatusCode refreshAnswer)
    {
        await using var gateway = factory.WithWebHostBuilder(webHost => webHost.ConfigureTestServices(services =>
        {
            services.Configure<AuthenticationOptions>(options => options.DefaultScheme = BffAuthenticationExtensions.CookieScheme);
            services.AddHttpClient(BffTokenRefresher.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new AnsweringHandler(refreshAnswer));
        }));
        using var client = gateway.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false,
            BaseAddress = new Uri("https://localhost"),
        });
        client.DefaultRequestHeaders.Add("Cookie", await SessionWithExpiredTokenAsync(gateway.Services));

        var response = await client.PostAsync("/bff/logout", content: null, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull().ToString().ShouldStartWith(GatewayApplicationFactory.EndSessionEndpoint);
        response.Headers.GetValues("Set-Cookie").ShouldContain(cookie =>
            cookie.StartsWith("__Host-roomy.bff=; expires=Thu, 01 Jan 1970", StringComparison.Ordinal));
    }

    private static async Task<string> SessionWithExpiredTokenAsync(IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(BffAuthenticationExtensions.CookieScheme);

        var properties = new AuthenticationProperties
        {
            IssuedUtc = DateTimeOffset.UtcNow.AddHours(-1),
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1),
        };
        properties.StoreTokens([
            new AuthenticationToken { Name = OidcTokenNames.ExpiresAt, Value = DateTimeOffset.UtcNow.AddMinutes(-5).ToString("o") },
            new AuthenticationToken { Name = OidcTokenNames.RefreshToken, Value = "refresh-token" },
        ]);

        var key = await options.SessionStore.ShouldNotBeNull().StoreAsync(TicketWith(new Claim("sub", "test-subject"), properties));
        var cookie = options.TicketDataFormat.Protect(TicketWith(new Claim(SessionKeyClaim, key), new AuthenticationProperties()));
        return $"{options.Cookie.Name}={cookie}";
    }

    private static AuthenticationTicket TicketWith(Claim claim, AuthenticationProperties properties) =>
        new(new ClaimsPrincipal(new ClaimsIdentity([claim], "test")), properties, BffAuthenticationExtensions.CookieScheme);

    private sealed class AnsweringHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(statusCode));
    }
}
