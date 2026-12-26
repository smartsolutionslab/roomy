using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Api;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.TestSupport;
using Response = SmartSolutionsLab.Roomy.Identity.Api.Endpoints.Response;
namespace SmartSolutionsLab.Roomy.Identity.IntegrationTests;

public sealed class AccountMeTests : IClassFixture<PostgresDatabaseFixture>, IDisposable
{
    private readonly PostgresDatabaseFixture fixture;
    private readonly WebApplicationFactory<IdentityApiHost> app;

    public AccountMeTests(PostgresDatabaseFixture fixture)
    {
        this.fixture = fixture;
        app = new WebApplicationFactory<IdentityApiHost>().WithWebHostBuilder(webHost => webHost
            .UseIdentitySettings(fixture.ConnectionString)
            .WithoutHostedServices()
            .WithTestAuthentication());
    }

    private async Task<KeycloakSubjectIdentifier> SeedActiveUserAsync(Email email, Role role)
    {
        var subject = KeycloakSubjectIdentifier.New();
        var user = User.Register(email, DisplayName.From("Test User"), role, subject);

        await using var context = fixture.CreateContext();
        context.Users.Add(user);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return subject;
    }

    private HttpClient ClientForSubject(KeycloakSubjectIdentifier subject) => app.CreateClient().AuthenticateAs(subject.Value);

    [Fact]
    public async Task Returns_the_administrator_projection_for_an_authenticated_admin()
    {
        var eMail = Email.From($"me-admin-{Guid.NewGuid():N}@example.com");
        var role = Role.Employee.GrantAdministrator();

        var subject = await SeedActiveUserAsync(eMail, role);

        var response = await ClientForSubject(subject).GetAsync("/account/me", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var account = await response.Content.ReadFromJsonAsync<Response.Account>(TestContext.Current.CancellationToken);
        account.ShouldNotBeNull();
        account.Role.ShouldBe("administrator");
    }

    [Fact]
    public async Task Returns_the_employee_projection_for_an_authenticated_employee()
    {
        var eMail = Email.From($"me-employee-{Guid.NewGuid():N}@example.com");
        var role = Role.Employee;

        var subject = await SeedActiveUserAsync(eMail, role);

        var response = await ClientForSubject(subject).GetAsync("/account/me", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var account = await response.Content.ReadFromJsonAsync<Response.Account>(TestContext.Current.CancellationToken);
        account.ShouldNotBeNull();
        account.Role.ShouldBe("employee");
    }

    [Fact]
    public async Task Returns_401_without_a_session()
    {
        var response = await app.CreateClient().GetAsync("/account/me", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ReadErrorAsync(response)).Code.ShouldBe("unauthorized");
    }

    [Fact]
    public async Task Returns_401_with_an_error_body_for_a_session_without_a_usable_subject()
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubjectHeader, "not-a-guid");

        var response = await client.GetAsync("/account/me", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var error = await ReadErrorAsync(response);
        error.Code.ShouldBe("no_subject");
        error.Message.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Returns_404_when_the_authenticated_subject_has_no_account()
    {
        var subjectId = KeycloakSubjectIdentifier.New();
        var response = await ClientForSubject(subjectId).GetAsync("/account/me", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    public void Dispose() => app.Dispose();

    private static async Task<ErrorDto> ReadErrorAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

    private sealed record ErrorDto(string Code, string Message);
}
