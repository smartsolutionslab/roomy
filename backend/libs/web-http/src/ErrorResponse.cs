using System.Text.Json.Serialization;

namespace SmartSolutionsLab.Roomy.Web.Http;

public sealed record ErrorResponse(
    string Code,
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Field = null);
