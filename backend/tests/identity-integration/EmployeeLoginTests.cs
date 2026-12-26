using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Api;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.TestSupport;
using Response = SmartSolutionsLab.Roomy.Identity.Api.Endpoints.Response;
namespace SmartSolutionsLab.Roomy.Identity.IntegrationTests;

public sealed class EmployeeLoginTests : IClassFixture<PostgresDatabaseFixture>, IDisposable
{
    private readonly PostgresDatabaseFixture fixture;
    private readonly WebApplicationFactory<IdentityApiHost> app;

    public EmployeeLoginTests(PostgresDatabaseFixture fixture)
    {
        this.fixture = fixture;
        app = new WebApplicationFactory<IdentityApiHost>().WithWebHostBuilder(webHost => webHost
            .UseIdentitySettings(fixture.ConnectionString)
            .WithoutHostedServices()
            .WithTestAuthentication());
    }

    [Fact]
    public async Task A_logged_in_employee_is_scoped_to_employee_capabilities()
    {
        var subject = await SeedActiveEmployeeAsync();
        var employee = LoggedInEmployee(subject);

        var account = await employee.GetAsync("/account/me", TestContext.Current.CancellationToken);
        account.StatusCode.ShouldBe(HttpStatusCode.OK);
        var projection = await account.Content
            .ReadFromJsonAsync<Response.Account>(TestContext.Current.CancellationToken);
        projection.ShouldNotBeNull();
        projection.Role.ShouldBe("employee");

        var adminSurface = await employee.GetAsync("/admin/users", TestContext.Current.CancellationToken);
        adminSurface.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<KeycloakSubjectIdentifier> SeedActiveEmployeeAsync()
    {
        var subject = KeycloakSubjectIdentifier.New();
        var user = User.Register(
            Email.From($"employee-login-{Guid.NewGuid():N}@example.com"),
            DisplayName.From("Test Employee"),
            Role.Employee,
            subject);

        await using var context = fixture.CreateContext();
        context.Users.Add(user);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return subject;
    }

    private HttpClient LoggedInEmployee(KeycloakSubjectIdentifier subject) => app.CreateClient().AuthenticateAs(subject.Value, "employee");

    public void Dispose() => app.Dispose();
}
