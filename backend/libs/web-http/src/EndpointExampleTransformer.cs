using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace SmartSolutionsLab.Roomy.Web.Http;

internal sealed class EndpointExampleTransformer(IOptions<JsonOptions> json) : IOpenApiOperationTransformer
{
    private const string JsonMediaType = "application/json";

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;

        foreach (var example in metadata.OfType<RequestExample>())
        {
            JsonBody(operation.RequestBody?.Content, "request body").Example = Serialize(example.Body);
        }

        foreach (var example in metadata.OfType<ResponseExample>())
        {
            ResponseBody(operation, example.StatusCode).Example = Serialize(example.Body);
        }

        foreach (var example in metadata.OfType<ErrorExample>())
        {
            var body = ResponseBody(operation, example.StatusCode);
            body.Examples ??= new Dictionary<string, IOpenApiExample>();
            body.Examples[example.Body.Code] = new OpenApiExample { Value = Serialize(example.Body) };
        }

        return Task.CompletedTask;
    }

    private static OpenApiMediaType ResponseBody(OpenApiOperation operation, int statusCode)
    {
        var status = statusCode.ToString(CultureInfo.InvariantCulture);
        return JsonBody(operation.Responses?.GetValueOrDefault(status)?.Content, $"{status} response");
    }

    private static OpenApiMediaType JsonBody(IDictionary<string, IOpenApiMediaType>? content, string part) =>
        content is not null && content.TryGetValue(JsonMediaType, out var body) && body is OpenApiMediaType mediaType
            ? mediaType
            : throw new InvalidOperationException($"The endpoint has an example for a JSON {part} that it does not declare.");

    private JsonNode? Serialize(object body) =>
        JsonSerializer.SerializeToNode(body, body.GetType(), json.Value.SerializerOptions);
}
