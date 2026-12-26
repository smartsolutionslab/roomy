using System.Text.Json.Serialization;

namespace SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;

internal sealed class RealmRoleAnswer
{
    [JsonPropertyName("id")]
    public string? Identifier { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}
