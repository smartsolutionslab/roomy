using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using SmartSolutionsLab.Roomy.Contracts.Identity;
using SmartSolutionsLab.Roomy.Organization.Api;
using Wolverine;
using Wolverine.Tracking;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

public sealed class ProvisioningReplyDeadLetterTests(PostgresDatabaseFixture fixture) : IClassFixture<PostgresDatabaseFixture>
{
    [Fact]
    public async Task A_reply_for_an_unknown_employee_is_dead_lettered_after_one_attempt()
    {
        await using var app = App();
        var reply = new UserRegistered(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "ada@example.com", AccountRole.Employee, Guid.CreateVersion7(), DateTimeOffset.UtcNow);

        var session = await app.Services.TrackActivity(TimeSpan.FromSeconds(30))
            .DoNotAssertOnExceptionsDetected()
            .ExecuteAndWaitAsync(context => context.EndpointFor(new Uri("local://durable")).SendAsync(reply));

        session.MovedToErrorQueue.SingleEnvelope<UserRegistered>().Attempts.ShouldBe(1);
        await using var context = fixture.CreateContext();
        var exceptionTypes = await context.Database
            .SqlQuery<string>($"SELECT exception_type AS \"Value\" FROM wolverine.wolverine_dead_letters")
            .ToListAsync(TestContext.Current.CancellationToken);
        exceptionTypes.ShouldHaveSingleItem().ShouldEndWith("TerminalConsumerFailureException");
    }

    private WebApplicationFactory<OrganizationApiHost> App() =>
        new WebApplicationFactory<OrganizationApiHost>().WithWebHostBuilder(webHost => webHost
            .UseOrganizationSettings(fixture.ConnectionString)
            .UseTestCredentialEncryption()
            .ConfigureTestServices(services => services.DisableAllExternalWolverineTransports()));
}
