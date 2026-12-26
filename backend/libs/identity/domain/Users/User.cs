using SmartSolutionsLab.Roomy.Identity.Domain.Users.Events;
using SmartSolutionsLab.Roomy.SharedKernel;

namespace SmartSolutionsLab.Roomy.Identity.Domain.Users;

public sealed class User : Aggregate
{
    private User(UserIdentifier identifier, Email email, DisplayName displayName, Role role, KeycloakSubjectIdentifier keycloakSubjectIdentifier)
    {
        Identifier = identifier;
        Email = email;
        DisplayName = displayName;
        Role = role;
        KeycloakSubjectIdentifier = keycloakSubjectIdentifier;
        Status = UserStatus.Active;
    }

    public UserIdentifier Identifier { get; }
    public Email Email { get; }
    public DisplayName DisplayName { get; }
    public Role Role { get; private set; }
    public KeycloakSubjectIdentifier KeycloakSubjectIdentifier { get; }
    public UserStatus Status { get; private set; }

    public bool IsAdministrator => Role.IsAdministrator;

    public static User Register(Email email, DisplayName displayName, Role role, KeycloakSubjectIdentifier keycloakSubjectIdentifier) =>
        Register(UserIdentifier.New(), email, displayName, role, keycloakSubjectIdentifier);

    public static User Register(
        UserIdentifier identifier,
        Email email,
        DisplayName displayName,
        Role role,
        KeycloakSubjectIdentifier keycloakSubjectIdentifier) =>
        new(identifier, email, displayName, role, keycloakSubjectIdentifier);

    public void GrantAdministrator(DateTimeOffset occurredAt)
    {
        if (Role.IsAdministrator) return;

        Role = Role.GrantAdministrator();
        RaiseDomainEvent(new AdministratorGranted(Identifier, occurredAt));
    }
}
