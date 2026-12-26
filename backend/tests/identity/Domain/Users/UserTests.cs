using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Identity.Domain.Users.Events;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Domain.Users;

public sealed class UserTests
{
    private static User RegisterEmployee() =>
        User.Register(Email.From("ada@example.com"), DisplayName.From("Ada Lovelace"), Role.Employee, KeycloakSubjectIdentifier.New());

    [Fact]
    public void Register_creates_an_active_account_linked_to_the_keycloak_subject()
    {
        var subject = KeycloakSubjectIdentifier.New();

        var user = User.Register(Email.From("ada@example.com"), DisplayName.From("Ada Lovelace"), Role.Employee, subject);

        user.Status.ShouldBe(UserStatus.Active);
        user.KeycloakSubjectIdentifier.ShouldBe(subject);
        user.Identifier.Value.ShouldNotBe(Guid.Empty);
        user.Email.Value.ShouldBe("ada@example.com");
        user.DisplayName.Value.ShouldBe("Ada Lovelace");
    }

    [Fact]
    public void Register_as_employee_is_an_employee_and_not_an_administrator()
    {
        var user = RegisterEmployee();

        user.IsAdministrator.ShouldBeFalse();
    }

    [Fact]
    public void Register_with_an_identifier_uses_the_supplied_identifier()
    {
        var identifier = UserIdentifier.New();

        var user = User.Register(
            identifier,
            Email.From("alan@example.com"),
            DisplayName.From("Alan Turing"),
            Role.Employee,
            KeycloakSubjectIdentifier.New());

        user.Identifier.ShouldBe(identifier);
    }

    [Fact]
    public void Register_as_administrator_is_an_administrator_and_still_an_employee()
    {
        var user = User.Register(
            Email.From("grace@example.com"),
            DisplayName.From("Grace Hopper"),
            Role.Employee.GrantAdministrator(),
            KeycloakSubjectIdentifier.New());

        user.IsAdministrator.ShouldBeTrue();
    }

    [Fact]
    public void GrantAdministrator_elevates_an_employee_and_keeps_the_employee_role()
    {
        var user = RegisterEmployee();

        user.GrantAdministrator(grantedAt);

        user.IsAdministrator.ShouldBeTrue();
    }

    [Fact]
    public void GrantAdministrator_raises_an_administrator_granted_event()
    {
        var user = RegisterEmployee();

        user.GrantAdministrator(grantedAt);

        var raised = user.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AdministratorGranted>();
        raised.UserId.ShouldBe(user.Identifier);
        raised.OccurredAt.ShouldBe(grantedAt);
    }

    [Fact]
    public void GrantAdministrator_is_idempotent_and_raises_no_further_event()
    {
        var user = RegisterEmployee();

        user.GrantAdministrator(grantedAt);
        user.GrantAdministrator(grantedAt.AddMinutes(1));

        user.IsAdministrator.ShouldBeTrue();
        user.DomainEvents.ShouldHaveSingleItem();
    }

    [Fact]
    public void GrantAdministrator_raises_nothing_for_an_account_already_an_administrator()
    {
        var user = User.Register(
            Email.From("grace@example.com"),
            DisplayName.From("Grace Hopper"),
            Role.Employee.GrantAdministrator(),
            KeycloakSubjectIdentifier.New());

        user.GrantAdministrator(grantedAt);

        user.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void ClearDomainEvents_empties_the_recorded_events()
    {
        var user = RegisterEmployee();
        user.GrantAdministrator(grantedAt);

        user.ClearDomainEvents();

        user.DomainEvents.ShouldBeEmpty();
    }

    private static readonly DateTimeOffset grantedAt = new(2026, 6, 9, 12, 0, 0, TimeSpan.Zero);
}
