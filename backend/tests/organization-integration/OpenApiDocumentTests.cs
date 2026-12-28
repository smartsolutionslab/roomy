using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Api;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

public sealed class OpenApiDocumentTests : IDisposable
{
    private readonly WebApplicationFactory<OrganizationApiHost> app;

    public OpenApiDocumentTests()
    {
        app = new WebApplicationFactory<OrganizationApiHost>().WithWebHostBuilder(webHost => webHost
            .UseOrganizationSettings()
            .WithoutHostedServices());
    }

    [Fact]
    public async Task Declares_no_problem_details_error_bodies()
    {
        var json = await app.CreateClient().GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        json.ShouldNotContain("application/problem+json");
    }

    [Theory]
    [InlineData("/offices", "400")]
    [InlineData("/employees", "409")]
    public async Task Types_a_rejected_request_as_error_response(string path, string status)
    {
        using var document = await GetDocumentAsync();

        document.RootElement.GetProperty("paths").GetProperty(path).GetProperty("post")
            .GetProperty("responses").GetProperty(status)
            .GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString()
            .ShouldBe("#/components/schemas/ErrorResponse");
    }

    [Theory]
    [InlineData("/offices", "201", "409", "office.name_taken")]
    [InlineData("/offices/{officeId}/rooms", "201", "409", "office.room_name_taken")]
    [InlineData("/employees", "202", "409", "employee.email_taken")]
    public async Task Shows_what_to_send_and_what_comes_back(string path, string created, string refused, string code)
    {
        using var document = await GetDocumentAsync();

        var operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty("post");
        operation.GetProperty("requestBody").GetProperty("content").GetProperty("application/json")
            .TryGetProperty("example", out _).ShouldBeTrue();
        operation.GetProperty("responses").GetProperty(created).GetProperty("content").GetProperty("application/json")
            .TryGetProperty("example", out _).ShouldBeTrue();
        operation.GetProperty("responses").GetProperty(refused).GetProperty("content").GetProperty("application/json")
            .GetProperty("examples").TryGetProperty(code, out _).ShouldBeTrue();
    }

    private async Task<JsonDocument> GetDocumentAsync() =>
        JsonDocument.Parse(await app.CreateClient()
            .GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken));

    public void Dispose() => app.Dispose();
}
