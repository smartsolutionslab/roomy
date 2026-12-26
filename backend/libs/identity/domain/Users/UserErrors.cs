using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Domain.Users;

public static class UserErrors
{
    private const string NotFoundCode = "user.not_found";

    public static Error NotFound(UserIdentifier identifier) =>
        Error.NotFound(NotFoundCode, $"No user exists with identifier '{identifier}'.");

    public static Error NotFound(KeycloakSubjectIdentifier subject) =>
        Error.NotFound(NotFoundCode, $"No user is linked to Keycloak subject '{subject}'.");
}
