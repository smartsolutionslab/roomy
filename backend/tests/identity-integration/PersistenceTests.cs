using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.IntegrationTests;

public sealed class PersistenceTests(PostgresDatabaseFixture fixture) : IClassFixture<PostgresDatabaseFixture>
{
    private static User RegisterEmployee(string email) =>
        User.Register(Email.From(email), DisplayName.From("Ada Lovelace"), Role.Employee, KeycloakSubjectIdentifier.New());

    private async Task PersistAsync(User user)
    {
        await using var context = fixture.CreateContext();
        await new UserRepository(context).AddAsync(user, TestContext.Current.CancellationToken);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Round_trips_an_employee()
    {
        var user = RegisterEmployee("provisioning@example.com");
        await PersistAsync(user);

        await using var context = fixture.CreateContext();
        var found = await new UserRepository(context).GetByIdentifierAsync(user.Identifier, TestContext.Current.CancellationToken);

        found.IsSuccess.ShouldBeTrue();
        found.Value.Identifier.ShouldBe(user.Identifier);
        found.Value.Email.ShouldBe(user.Email);
        found.Value.DisplayName.ShouldBe(user.DisplayName);
        found.Value.Role.IsAdministrator.ShouldBeFalse();
        found.Value.Status.ShouldBe(UserStatus.Active);
        found.Value.KeycloakSubjectIdentifier.ShouldBe(user.KeycloakSubjectIdentifier);
    }

    [Fact]
    public async Task Round_trips_an_administrator()
    {
        var subject = KeycloakSubjectIdentifier.New();
        var user = User.Register(
            Email.From("admin@example.com"),
            DisplayName.From("Grace Hopper"),
            Role.Employee.GrantAdministrator(),
            subject);
        await PersistAsync(user);

        await using var context = fixture.CreateContext();
        var found = await new UserRepository(context).GetByIdentifierAsync(user.Identifier, TestContext.Current.CancellationToken);

        found.IsSuccess.ShouldBeTrue();
        found.Value.Status.ShouldBe(UserStatus.Active);
        found.Value.Role.IsAdministrator.ShouldBeTrue();
        found.Value.KeycloakSubjectIdentifier.ShouldBe(subject);
    }

    [Fact]
    public async Task GetByIdentifier_returns_NotFound_for_an_unknown_identifier()
    {
        await using var context = fixture.CreateContext();
        var found = await new UserRepository(context).GetByIdentifierAsync(UserIdentifier.New(), TestContext.Current.CancellationToken);

        found.IsFailure.ShouldBeTrue();
        found.Error.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task ExistsByEmail_reflects_whether_the_email_is_taken()
    {
        var user = RegisterEmployee("taken@example.com");
        await PersistAsync(user);

        await using var context = fixture.CreateContext();
        var users = new UserRepository(context);

        (await users.ExistsByEmailAsync(Email.From("taken@example.com"), TestContext.Current.CancellationToken))
            .ShouldBeTrue();
        (await users.ExistsByEmailAsync(Email.From("absent@example.com"), TestContext.Current.CancellationToken))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task Rejects_a_second_account_with_the_same_email()
    {
        await PersistAsync(RegisterEmployee("duplicate@example.com"));

        await Should.ThrowAsync<DbUpdateException>(() => PersistAsync(RegisterEmployee("duplicate@example.com")));
    }

    [Fact]
    public async Task Rejects_two_accounts_linked_to_the_same_keycloak_subject()
    {
        var subject = KeycloakSubjectIdentifier.New();

        await PersistAsync(User.Register(Email.From("subject-one@example.com"), DisplayName.From("Ada Lovelace"), Role.Employee, subject));

        await Should.ThrowAsync<DbUpdateException>(
            () => PersistAsync(User.Register(Email.From("subject-two@example.com"), DisplayName.From("Ada Lovelace"), Role.Employee, subject)));
    }

    [Fact]
    public async Task Refuses_to_store_an_account_without_a_keycloak_subject()
    {
        await using var context = fixture.CreateContext();

        var thrown = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO users (identifier, email, display_name, is_administrator, status) VALUES ({Guid.CreateVersion7()}, 'no-subject@example.com', 'Ada Lovelace', false, 'Active')",
            TestContext.Current.CancellationToken));

        thrown.SqlState.ShouldBe(PostgresErrorCodes.NotNullViolation);
        thrown.ColumnName.ShouldBe("keycloak_subject_identifier");
    }
}
