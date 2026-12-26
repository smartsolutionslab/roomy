using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace SmartSolutionsLab.Roomy.Web.Http.Tests;

public class ExceptionHandlingTests
{
    [Theory]
    [InlineData(StatusCodes.Status401Unauthorized, "unauthorized", "Unauthorized")]
    [InlineData(StatusCodes.Status403Forbidden, "forbidden", "Forbidden")]
    [InlineData(StatusCodes.Status415UnsupportedMediaType, "unsupported_media_type", "Unsupported Media Type")]
    public async Task An_error_status_without_a_body_gets_an_error_response(int status, string code, string message)
    {
        await using var app = await StartAsync("Production");

        var response = await ClientOf(app).GetAsync($"/bodyless/{status}", TestContext.Current.CancellationToken);

        ((int)response.StatusCode).ShouldBe(status);
        (await ReadErrorAsync(response)).ShouldBe(new ErrorResponse(code, message));
    }

    [Fact]
    public async Task An_error_that_already_has_a_body_keeps_it()
    {
        await using var app = await StartAsync("Production");

        var response = await ClientOf(app).GetAsync("/with-body", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadErrorAsync(response)).ShouldBe(new ErrorResponse("no_seat", "No seat is left."));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task A_body_that_cannot_be_read_is_a_bad_request_with_an_error_response(string environment)
    {
        await using var app = await StartAsync(environment);
        using var malformed = new StringContent("{ not json", Encoding.UTF8, "application/json");

        var response = await ClientOf(app).PostAsync("/json", malformed, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadErrorAsync(response)).ShouldBe(new ErrorResponse("bad_request", "Bad Request"));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task A_missing_parameter_is_a_bad_request_with_an_error_response(string environment)
    {
        await using var app = await StartAsync(environment);

        var response = await ClientOf(app).GetAsync("/date", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadErrorAsync(response)).ShouldBe(new ErrorResponse("bad_request", "Bad Request"));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task An_unexpected_exception_is_an_error_response_without_its_details(string environment)
    {
        await using var app = await StartAsync(environment);

        var response = await ClientOf(app).GetAsync("/unexpected", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await ReadErrorAsync(response)).ShouldBe(new ErrorResponse("internal_server_error", "Internal Server Error"));
    }

    private static async Task<WebApplication> StartAsync(string environment)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddRoomyExceptionHandling();

        var app = builder.Build();
        app.UseRoomyExceptionHandling();
        app.MapGet("/bodyless/{status:int}", (int status) => Results.StatusCode(status));
        app.MapGet("/with-body", () => Results.Json(new ErrorResponse("no_seat", "No seat is left."), statusCode: StatusCodes.Status409Conflict));
        app.MapPost("/json", (ErrorResponse body) => body);
        app.MapGet("/date", (DateOnly date) => date);
        app.MapGet("/unexpected", string () => throw new InvalidOperationException("the secret detail"));

        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static HttpClient ClientOf(WebApplication app) => new() { BaseAddress = new Uri(app.Urls.Single()) };

    private static async Task<ErrorResponse> ReadErrorAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
}
