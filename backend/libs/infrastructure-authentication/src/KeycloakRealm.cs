namespace SmartSolutionsLab.Roomy.Infrastructure.Authentication;

public static class KeycloakRealm
{
    public static Uri Address(Uri keycloakBaseAddress, string realm) =>
        new($"{keycloakBaseAddress.ToString().TrimEnd('/')}/realms/{realm}");
}
