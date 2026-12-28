using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Shouldly;
using SmartSolutionsLab.Roomy.SharedKernel.Results;
using SmartSolutionsLab.Roomy.Web.Http;

namespace SmartSolutionsLab.Roomy.Web.Http.Tests;

public class OpenApiDocumentationTests
{
    private const string RealmAddress = "https://keycloak.localhost/realms/roomy/protocol/openid-connect";

    private static readonly Seat window = new("Window", new DateOnly(2026, 3, 2));

    [Fact]
    public async Task Declares_the_keycloak_sign_in_of_the_configured_realm()
    {
        var document = await DocumentAsync(app => app.MapGet("/seats", () => window));

        var scheme = document.GetProperty("components").GetProperty("securitySchemes").GetProperty("keycloak");
        scheme.GetProperty("type").GetString().ShouldBe("oauth2");
        var flow = scheme.GetProperty("flows").GetProperty("authorizationCode");
        flow.GetProperty("authorizationUrl").GetString().ShouldBe($"{RealmAddress}/auth");
        flow.GetProperty("tokenUrl").GetString().ShouldBe($"{RealmAddress}/token");
    }

    [Fact]
    public async Task Requires_the_sign_in_only_where_the_endpoint_does()
    {
        var document = await DocumentAsync(app =>
        {
            app.MapGet("/open", () => window);
            app.MapGet("/seats", () => window).RequireAuthorization();
            app.MapGet("/admin", () => window).RequireAdministrator();
            app.MapGet("/exempt", () => window).RequireAuthorization().AllowAnonymous();
        });

        Operation(document, "/open").TryGetProperty("security", out _).ShouldBeFalse();
        Operation(document, "/exempt").TryGetProperty("security", out _).ShouldBeFalse();
        Operation(document, "/seats").GetProperty("security")[0].TryGetProperty("keycloak", out _).ShouldBeTrue();
        Operation(document, "/admin").GetProperty("security")[0].TryGetProperty("keycloak", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Shows_the_request_and_response_examples_as_the_api_serializes_them()
    {
        var document = await DocumentAsync(app => app.MapPost("/seats", (Seat seat) => seat)
            .Produces<Seat>(StatusCodes.Status201Created)
            .WithRequestExample(window)
            .WithResponseExample(StatusCodes.Status201Created, window));

        var operation = Operation(document, "/seats", "post");
        const string Expected = """{"name":"Window","freeFrom":"2026-03-02"}""";
        Json(operation.GetProperty("requestBody")).GetProperty("example").GetRawText().ShouldBeJson(Expected);
        Json(operation.GetProperty("responses").GetProperty("201")).GetProperty("example").GetRawText().ShouldBeJson(Expected);
    }

    [Fact]
    public async Task Shows_every_named_error_of_a_status_under_its_code()
    {
        var document = await DocumentAsync(app => app.MapGet("/seats", () => window)
            .ProducesError(
                StatusCodes.Status409Conflict,
                Error.Conflict("seat_taken", "The seat is taken."),
                Error.Conflict("seat_broken", "The seat is broken.")));

        var examples = Json(Operation(document, "/seats").GetProperty("responses").GetProperty("409")).GetProperty("examples");
        examples.EnumerateObject().Select(example => example.Name).ShouldBe(["seat_taken", "seat_broken"], ignoreOrder: true);
        examples.GetProperty("seat_taken").GetProperty("value").GetRawText()
            .ShouldBeJson("""{"code":"seat_taken","message":"The seat is taken."}""");
    }

    [Fact]
    public async Task Refuses_an_example_for_a_response_the_endpoint_does_not_declare()
    {
        await using var app = await StartAsync(host => host.MapGet("/seats", () => window)
            .WithResponseExample(StatusCodes.Status418ImATeapot, window));
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.ShouldBeFalse();
    }

    private static JsonElement Operation(JsonElement document, string path, string method = "get") =>
        document.GetProperty("paths").GetProperty(path).GetProperty(method);

    private static JsonElement Json(JsonElement body) => body.GetProperty("content").GetProperty("application/json");

    private static async Task<JsonElement> DocumentAsync(Action<WebApplication> mapEndpoints)
    {
        await using var app = await StartAsync(mapEndpoints);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        return await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", TestContext.Current.CancellationToken);
    }

    private static async Task<WebApplication> StartAsync(Action<WebApplication> mapEndpoints)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddRoomyApiDefaults(new Uri("https://keycloak.localhost"), "roomy");
        var app = builder.Build();
        app.MapOpenApi();
        mapEndpoints(app);

        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    internal sealed record Seat(string Name, DateOnly FreeFrom);
}

internal static class JsonAssertions
{
    public static void ShouldBeJson(this string actual, string expected) =>
        JsonElement.DeepEquals(JsonElement.Parse(actual), JsonElement.Parse(expected)).ShouldBeTrue(actual);
}
