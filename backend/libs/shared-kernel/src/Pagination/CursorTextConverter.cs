using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartSolutionsLab.Roomy.SharedKernel.Pagination;

// PostgreSQL text cannot hold a NUL character: it fails the query, which would turn a tampered cursor into a 500.
internal sealed class CursorTextConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        return text is null || text.Contains('\0') ? throw new JsonException() : text;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
