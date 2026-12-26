using System.Text.Json.Serialization;

namespace SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;

internal sealed class AdminTokenAnswer
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; init; }

    [JsonPropertyName("expires_in")]
    public int ExpiresInSeconds { get; init; }
}
