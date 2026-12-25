using System.Security.Claims;
using System.Text.Json;

namespace SmartSolutionsLab.Roomy.Infrastructure.Authentication;

// Keycloak carries realm roles in a nested `realm_access.roles` array, which the token handlers surface as a
// single JSON-valued claim rather than individual role claims. The admin authorization policy gates on
// RequireRole, so the gateway and the context APIs flatten those roles to ClaimTypes.Role claims (ADR-0013).
public static class KeycloakRealmRoles
{
    private const string RealmAccessClaim = "realm_access";

    public static void AddRoleClaims(ClaimsPrincipal? principal)
    {
        if (principal?.Identity is not ClaimsIdentity identity) return;

        foreach (var role in ReadRoles(identity.FindFirst(RealmAccessClaim)?.Value))
        {
            if (!identity.HasClaim(ClaimTypes.Role, role))
            {
                identity.AddClaim(new Claim(ClaimTypes.Role, role));
            }
        }
    }

    private static string[] ReadRoles(string? realmAccess)
    {
        if (string.IsNullOrWhiteSpace(realmAccess)) return [];

        try
        {
            using var document = JsonDocument.Parse(realmAccess);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return [];
            if (!document.RootElement.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array) return [];

            return
            [
                .. roles.EnumerateArray()
                    .Where(role => role.ValueKind == JsonValueKind.String)
                    .Select(role => role.GetString())
                    .OfType<string>()
                    .Where(name => !string.IsNullOrWhiteSpace(name)),
            ];
        }
        // Text that is not valid Unicode surfaces as ArgumentException from Parse and as
        // InvalidOperationException from GetString, not as JsonException.
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
        {
            return [];
        }
    }
}
