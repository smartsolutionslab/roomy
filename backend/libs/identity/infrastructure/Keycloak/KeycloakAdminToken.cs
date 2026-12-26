namespace SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;

public sealed class KeycloakAdminToken(string value, DateTimeOffset expiresAt)
{
    public string Value { get; } = value;

    public DateTimeOffset ExpiresAt { get; } = expiresAt;
}
