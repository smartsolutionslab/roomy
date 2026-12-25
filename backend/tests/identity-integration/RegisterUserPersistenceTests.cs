using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using SmartSolutionsLab.Roomy.Contracts.Identity;
using SmartSolutionsLab.Roomy.Identity.Application;
using SmartSolutionsLab.Roomy.Identity.Application.Commands;
using SmartSolutionsLab.Roomy.Identity.Application.Commands.Handlers;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.Infrastructure.Messaging;
using SmartSolutionsLab.Roomy.SharedKernel.Results;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Postgresql;
using Wolverine.Runtime;
using Wolverine.Tracking;

namespace SmartSolutionsLab.Roomy.Identity.IntegrationTests;

public sealed class RegisterUserPersistenceTests(PostgresDatabaseFixture fixture) : IClassFixture<PostgresDatabaseFixture>
{
    [Fact]
    public async Task The_handler_persists_the_user_and_publishes_once_without_a_wolverine_consumer_around_it()
    {
        using var host = await StartWolverineAsync();
        var subject = KeycloakSubjectIdentifier.New();
        var command = new RegisterUser(
            UserIdentifier.New(),
            EmployeeId: Guid.CreateVersion7(),
            Email.From("direct-dispatch@example.com"),
            DisplayName.From("Ada Lovelace"),
            Role.Employee,
            InitialPassword: "correct horse");

        var session = await host.TrackActivity().ExecuteAndWaitAsync(RegisterAsync);

        await using var readContext = fixture.CreateContext();
        var stored = await new UserRepository(readContext)
            .GetByIdentifierAsync(command.UserIdentifier, TestContext.Current.CancellationToken);
        stored.IsSuccess.ShouldBeTrue();
        stored.Value.Status.ShouldBe(UserStatus.Active);
        stored.Value.KeycloakSubjectIdentifier.ShouldBe(subject);
        session.Sent.SingleMessage<UserRegistered>().UserId.ShouldBe(command.UserIdentifier.Value);

        async Task RegisterAsync(IMessageContext _)
        {
            await using var context = fixture.CreateContext();
            var result = await HandlerFor(host, context, subject).HandleAsync(command, TestContext.Current.CancellationToken);
            result.IsSuccess.ShouldBeTrue();
        }
    }

    private async Task<IHost> StartWolverineAsync() =>
        await Host.CreateDefaultBuilder()
            .UseWolverine(options =>
            {
                options.PersistMessagesWithPostgresql(fixture.ConnectionString);
                options.Discovery.DisableConventionalDiscovery();
                options.PublishMessage<UserRegistered>().ToLocalQueue("user-registered-probe");
            })
            .StartAsync();

    private static RegisterUserHandler HandlerFor(IHost host, IdentityDbContext context, KeycloakSubjectIdentifier subject)
    {
        var outbox = new WolverineIntegrationEventOutbox(
            new DbContextOutbox(host.Services.GetRequiredService<IWolverineRuntime>(), []),
            host.MessageBus());

        return new RegisterUserHandler(
            new UserRepository(context),
            new SucceedingIdentityProvider(subject),
            new IdentityUnitOfWork(context, outbox, TimeProvider.System),
            new WolverineIntegrationEventPublisher(host.MessageBus()),
            TimeProvider.System);
    }

    private sealed class SucceedingIdentityProvider(KeycloakSubjectIdentifier subject) : IIdentityProviderPort
    {
        public Task<Result<KeycloakSubjectIdentifier>> ProvisionUserAsync(
            UserIdentifier userIdentifier,
            Email email,
            DisplayName displayName,
            string initialPassword,
            Role role,
            CancellationToken cancellationToken) => Task.FromResult(Result.Success(subject));

        public Task<Result> AssignAdministratorRoleAsync(KeycloakSubjectIdentifier subject, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }
}
