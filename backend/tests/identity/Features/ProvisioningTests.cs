using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Integration;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Contracts.Identity;
using SmartSolutionsLab.Roomy.Identity.Application.Commands;
using SmartSolutionsLab.Roomy.Identity.Application.Commands.Handlers;
using SmartSolutionsLab.Roomy.Identity.Application.Ports;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Features;

public sealed class ProvisioningTests
{
    private static RegisterUser Command(Role role) =>
        new(
            UserIdentifier.New(),
            EmployeeIdentifier.New(),
            Email.From("ada@example.com"),
            DisplayName.From("Ada Lovelace"),
            role,
            InitialPassword: "correct horse");

    [Fact]
    public async Task Provisioning_an_employee_persists_an_active_account_and_publishes_user_registered()
    {
        var subject = KeycloakSubjectIdentifier.New();
        var added = new List<User>();
        var users = Substitute.For<IUserRepository>();
        _ = users.AddAsync(Arg.Do<User>(added.Add), Arg.Any<CancellationToken>());
        var published = new List<IIntegrationEvent>();
        var publisher = Substitute.For<IIntegrationEventPublisher>();
        _ = publisher.PublishAsync(Arg.Do<IIntegrationEvent>(published.Add), Arg.Any<CancellationToken>());
        var handler = new RegisterUserHandler(
            users,
            IdentityProviderSucceeding(subject),
            Substitute.For<IUnitOfWork>(),
            publisher,
            TimeProvider.System);
        var command = Command(Role.Employee);

        var result = await handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        var saved = added.ShouldHaveSingleItem();
        saved.Identifier.ShouldBe(command.UserIdentifier);
        saved.Status.ShouldBe(UserStatus.Active);
        saved.KeycloakSubjectIdentifier.ShouldBe(subject);

        var registered = published.ShouldHaveSingleItem().ShouldBeOfType<UserRegistered>();
        registered.UserId.ShouldBe(command.UserIdentifier.Value);
        registered.EmployeeId.ShouldBe(command.EmployeeIdentifier.Value);
        registered.Email.ShouldBe("ada@example.com");
        registered.Role.ShouldBe(AccountRole.Employee);
        registered.KeycloakSubjectId.ShouldBe(subject.Value);
    }

    [Fact]
    public async Task Provisioning_an_administrator_publishes_the_administrator_role()
    {
        var published = new List<IIntegrationEvent>();
        var publisher = Substitute.For<IIntegrationEventPublisher>();
        _ = publisher.PublishAsync(Arg.Do<IIntegrationEvent>(published.Add), Arg.Any<CancellationToken>());
        var handler = new RegisterUserHandler(
            Substitute.For<IUserRepository>(),
            IdentityProviderSucceeding(KeycloakSubjectIdentifier.New()),
            Substitute.For<IUnitOfWork>(),
            publisher,
            TimeProvider.System);

        await handler.HandleAsync(Command(Role.Employee.GrantAdministrator()), TestContext.Current.CancellationToken);

        var registered = published.ShouldHaveSingleItem().ShouldBeOfType<UserRegistered>();
        registered.Role.ShouldBe(AccountRole.Administrator);
    }

    [Fact]
    public async Task Provisioning_saves_the_account_before_it_publishes_user_registered()
    {
        var users = Substitute.For<IUserRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var publisher = Substitute.For<IIntegrationEventPublisher>();
        var handler = new RegisterUserHandler(
            users,
            IdentityProviderSucceeding(KeycloakSubjectIdentifier.New()),
            unitOfWork,
            publisher,
            TimeProvider.System);

        await handler.HandleAsync(Command(Role.Employee), TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            users.AddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
            unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            publisher.PublishAsync(Arg.Any<UserRegistered>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task A_failed_save_publishes_nothing()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("the save failed"));
        var publisher = Substitute.For<IIntegrationEventPublisher>();
        var handler = new RegisterUserHandler(
            Substitute.For<IUserRepository>(),
            IdentityProviderSucceeding(KeycloakSubjectIdentifier.New()),
            unitOfWork,
            publisher,
            TimeProvider.System);

        await Should.ThrowAsync<InvalidOperationException>(
            () => handler.HandleAsync(Command(Role.Employee), TestContext.Current.CancellationToken));

        await publisher.DidNotReceive().PublishAsync(Arg.Any<IIntegrationEvent>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("password_rejected", UserProvisioningFailureReason.PasswordRejected)]
    [InlineData("email_taken", UserProvisioningFailureReason.EmailTaken)]
    public async Task A_terminal_provisioning_failure_compensates_the_saga_and_persists_nothing(
        string providerErrorCode,
        UserProvisioningFailureReason expectedReason)
    {
        var users = Substitute.For<IUserRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var published = new List<IIntegrationEvent>();
        var publisher = Substitute.For<IIntegrationEventPublisher>();
        _ = publisher.PublishAsync(
            Arg.Do<IIntegrationEvent>(published.Add),
            Arg.Any<CancellationToken>());
        var handler = new RegisterUserHandler(
            users,
            IdentityProviderFailing(new Error(providerErrorCode, "provisioning failed")),
            unitOfWork,
            publisher,
            TimeProvider.System);
        var command = Command(Role.Employee);

        var result = await handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        await users.DidNotReceive().AddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var failed = published.ShouldHaveSingleItem().ShouldBeOfType<UserProvisioningFailed>();
        failed.UserId.ShouldBe(command.UserIdentifier.Value);
        failed.EmployeeId.ShouldBe(command.EmployeeIdentifier.Value);
        failed.Reason.ShouldBe(expectedReason);
    }

    [Fact]
    public async Task A_transient_provisioning_failure_is_retryable_and_does_not_compensate()
    {
        var users = Substitute.For<IUserRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var published = new List<IIntegrationEvent>();
        var publisher = Substitute.For<IIntegrationEventPublisher>();
        _ = publisher.PublishAsync(Arg.Do<IIntegrationEvent>(published.Add), Arg.Any<CancellationToken>());
        var handler = new RegisterUserHandler(
            users,
            IdentityProviderFailing(new Error("provider_error", "the identity provider is unavailable")),
            unitOfWork,
            publisher,
            TimeProvider.System);

        var result = await handler.HandleAsync(Command(Role.Employee), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        await users.DidNotReceive().AddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        published.ShouldBeEmpty();
    }

    private static IIdentityProviderPort IdentityProviderSucceeding(KeycloakSubjectIdentifier subject)
    {
        var identityProvider = Substitute.For<IIdentityProviderPort>();
        identityProvider.ProvisionUserAsync(
                Arg.Any<UserIdentifier>(),
                Arg.Any<Email>(),
                Arg.Any<DisplayName>(),
                Arg.Any<string>(),
                Arg.Any<Role>(),
                Arg.Any<CancellationToken>())
            .Returns(Result.Success(subject));
        return identityProvider;
    }

    private static IIdentityProviderPort IdentityProviderFailing(Error error)
    {
        var identityProvider = Substitute.For<IIdentityProviderPort>();
        identityProvider.ProvisionUserAsync(
                Arg.Any<UserIdentifier>(),
                Arg.Any<Email>(),
                Arg.Any<DisplayName>(),
                Arg.Any<string>(),
                Arg.Any<Role>(),
                Arg.Any<CancellationToken>())
            .Returns(Result.Failure<KeycloakSubjectIdentifier>(error));
        return identityProvider;
    }
}
