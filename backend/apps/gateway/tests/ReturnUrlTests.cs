using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace SmartSolutionsLab.Roomy.Gateway.Tests;

public sealed class ReturnUrlTests(GatewayApplicationFactory factory) : IClassFixture<GatewayApplicationFactory>
{
    [Theory]
    [InlineData("//evil.example")]
    [InlineData("///evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("evil.example")]
    [InlineData("")]
    public async Task A_return_url_outside_the_own_origin_leads_to_the_start_page(string returnUrl)
    {
        var location = await LoginLocationAsync(returnUrl);

        location.ShouldBe("/");
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/attendance/occupancy")]
    [InlineData("/attendance/reserve?date=2026-12-28&next=//room")]
    public async Task A_return_url_within_the_own_origin_is_followed(string returnUrl)
    {
        var location = await LoginLocationAsync(returnUrl);

        location.ShouldBe(returnUrl);
    }

    private async Task<string> LoginLocationAsync(string returnUrl)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        client.DefaultRequestHeaders.Add(GatewayTestAuthHandler.AuthenticatedHeader, "true");

        var response = await client.GetAsync($"/bff/login?returnUrl={Uri.EscapeDataString(returnUrl)}", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        return response.Headers.Location.ShouldNotBeNull().OriginalString;
    }
}
