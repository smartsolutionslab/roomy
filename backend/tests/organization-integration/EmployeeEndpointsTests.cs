using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Integration;
using SmartSolutionsLab.Roomy.Infrastructure.Messaging;
using SmartSolutionsLab.Roomy.Organization.Api;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

public sealed class EmployeeEndpointsTests : IClassFixture<PostgresDatabaseFixture>, IDisposable
{
    private readonly PostgresDatabaseFixture fixture;
    private readonly WebApplicationFactory<OrganizationApiHost> app;
    private readonly CapturingOutbox outbox = new();

    public EmployeeEndpointsTests(PostgresDatabaseFixture fixture)
    {
        this.fixture = fixture;
        SeedCompany(fixture);

        app = new WebApplicationFactory<OrganizationApiHost>().WithWebHostBuilder(webHost =>
        {
            webHost.UseSetting("ConnectionStrings:organization", fixture.ConnectionString);
            webHost.UseSetting("ConnectionStrings:rabbitmq", "amqp://guest:guest@localhost:5672");
            webHost.UseSetting("Keycloak:BaseAddress", "http://keycloak.localhost");
            webHost.UseSetting("Keycloak:Realm", "roomy");
            webHost.UseSetting("Company:Name", "Roomy Test Company");
            webHost.UseSetting("DefaultAdmin:Email", "default-admin@roomy.test");
            webHost.UseSetting("DefaultAdmin:DisplayName", "Default Admin");
            webHost.UseSetting("DefaultAdmin:InitialPassword", "default-admin-password");
            webHost.UseSetting("CredentialEncryption:ActiveKeyId", "test");
            webHost.UseSetting("CredentialEncryption:Keys:test", "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=");

            webHost.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                services.RemoveAll<IIntegrationEventOutbox>();
                services.AddSingleton<IIntegrationEventOutbox>(outbox);
                services.AddAuthentication(TestAuthHandler.SchemeName)
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            });
        });
    }

    [Fact]
    public async Task An_administrator_hires_a_colleague_and_gets_202_provisioning()
    {
        var response = await ClientWithRoles("administrator")
            .PostAsJsonAsync("/employees", Hire("ada@example.com"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var hired = await response.Content.ReadFromJsonAsync<HiredEmployeeDto>(TestContext.Current.CancellationToken);
        hired.ShouldNotBeNull();
        hired.EmployeeId.ShouldNotBe(Guid.Empty);
        hired.UserId.ShouldNotBe(Guid.Empty);
        hired.State.ShouldBe("Provisioning");
    }

    [Fact]
    public async Task The_published_hire_carries_the_initial_credential_only_as_ciphertext()
    {
        await ClientWithRoles("administrator")
            .PostAsJsonAsync("/employees", Hire("ada@example.com"), TestContext.Current.CancellationToken);

        var hired = outbox.Published
            .OfType<SmartSolutionsLab.Roomy.Contracts.Organization.EmployeeHired>()
            .ShouldHaveSingleItem();
        hired.EncryptedInitialPassword.ShouldNotBe("transient-pw");
        hired.EncryptedInitialPassword.ShouldNotContain("transient-pw");
    }

    [Fact]
    public async Task A_non_administrator_is_forbidden()
    {
        var response = await ClientWithRoles()
            .PostAsJsonAsync("/employees", Hire("bob@example.com"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_request_without_a_session_is_unauthorized()
    {
        var response = await app.CreateClient()
            .PostAsJsonAsync("/employees", Hire("eve@example.com"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("", "ada@example.com", "Employee", "pw")]
    [InlineData("Ada", "not-an-email", "Employee", "pw")]
    [InlineData("Ada", "ada@example.com", "Wizard", "pw")]
    [InlineData("Ada", "ada@example.com", "Employee", "")]
    public async Task An_invalid_hire_is_rejected_with_400(string name, string email, string role, string password)
    {
        var response = await ClientWithRoles("administrator").PostAsJsonAsync(
            "/employees",
            new HireDto(name, email, role, password),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task The_directory_without_a_session_is_unauthorized()
    {
        var response = await app.CreateClient().GetAsync("/employees", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/employees")]
    [InlineData("/employees?q=Hannah")]
    public async Task A_non_administrator_is_forbidden_from_the_directory(string path)
    {
        var response = await ClientWithRoles().GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken);
        error.ShouldNotBeNull().Code.ShouldBe("forbidden");
    }

    [Theory]
    [InlineData("")]
    [InlineData("&q=%20%20")]
    public async Task The_directory_without_a_query_lists_every_employee_once_ordered_by_name(string blankQuery)
    {
        var names = new[] { "Zora Quill", "Mara Quill", "Abel Quill", "Mara Quill" };
        var seeded = await SeedEmployeesAsync(names);

        var listed = await ReadAllPagesAsync($"/employees?limit=2{blankQuery}");

        listed.Select(employee => employee.EmployeeId).ShouldBeUnique();
        listed.Where(employee => seeded.Contains(employee.EmployeeId))
            .Select(employee => employee.Name)
            .ShouldBe(["Abel Quill", "Mara Quill", "Mara Quill", "Zora Quill"]);
    }

    [Fact]
    public async Task A_query_with_a_typo_returns_only_similar_names_the_most_similar_first()
    {
        await SeedEmployeesAsync(EmployeeNameSamples.Corpus);

        var page = await GetPageAsync("/employees?q=" + EmployeeNameSamples.TypoQuery);

        var names = page.Items.Select(employee => employee.Name).ToList();
        names.ShouldNotContain("Alan Turing");
        names.ShouldContain(EmployeeNameSamples.TypoTarget);
        names.ShouldContain(EmployeeNameSamples.LooserTypoMatch);
        names.IndexOf(EmployeeNameSamples.TypoTarget).ShouldBeLessThan(names.IndexOf(EmployeeNameSamples.LooserTypoMatch));
    }

    [Theory]
    [InlineData(EmployeeNameSamples.AccentStrippedGivenNameQuery)]
    [InlineData(EmployeeNameSamples.AccentStrippedSurnameQuery)]
    public async Task A_query_without_accents_finds_an_accented_name(string query)
    {
        await SeedEmployeesAsync(EmployeeNameSamples.Corpus);

        var page = await GetPageAsync("/employees?q=" + query);

        page.Items.ShouldContain(employee => employee.Name == EmployeeNameSamples.AccentedTarget);
    }

    [Fact]
    public async Task Search_paging_is_stable_when_a_matching_employee_is_hired_mid_scroll()
    {
        var surname = $"Zylit{Guid.NewGuid():N}";
        var family = await SeedEmployeesAsync([$"Aaron {surname}", $"Bea {surname}", $"Cora {surname}", $"Dan {surname}", $"Eve {surname}"]);
        var path = $"/employees?q={surname}&limit=2";
        var firstPage = await GetPageAsync(path);

        await SeedEmployeesAsync([$"Zoe {surname}"]);
        var furtherPages = await ReadAllPagesAsync(path, firstPage.NextCursor.ShouldNotBeNull());

        var seen = firstPage.Items.Concat(furtherPages).Select(employee => employee.EmployeeId).ToList();
        seen.ShouldBeUnique();
        family.ShouldBeSubsetOf(seen);
    }

    [Theory]
    [InlineData("?limit=0")]
    [InlineData("?cursor=not-a-cursor")]
    [InlineData("?q=Han%00nah")]
    public async Task A_malformed_directory_request_is_rejected_with_400(string query)
    {
        var response = await ClientWithRoles("administrator").GetAsync("/employees" + query, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_query_longer_than_the_maximum_is_rejected_with_400()
    {
        var response = await ClientWithRoles("administrator")
            .GetAsync("/employees?q=" + new string('a', 101), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_cursor_of_the_unfiltered_directory_is_rejected_with_a_query()
    {
        await SeedEmployeesAsync(["Hannah Quill", "Hannah Rook"]);
        var unfiltered = await GetPageAsync("/employees?limit=1");
        var cursor = Uri.EscapeDataString(unfiltered.NextCursor.ShouldNotBeNull());

        var response = await ClientWithRoles("administrator")
            .GetAsync($"/employees?q=Hannah&cursor={cursor}", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    public void Dispose() => app.Dispose();

    private async Task<PageDto> GetPageAsync(string path)
    {
        var page = await ClientWithRoles("administrator").GetFromJsonAsync<PageDto>(path, TestContext.Current.CancellationToken);
        return page.ShouldNotBeNull();
    }

    private async Task<List<EmployeeDto>> ReadAllPagesAsync(string path, string? fromCursor = null)
    {
        var employees = new List<EmployeeDto>();
        var cursor = fromCursor;
        do
        {
            var page = await GetPageAsync(cursor is null ? path : $"{path}&cursor={Uri.EscapeDataString(cursor)}");
            page.Items.ShouldNotBeEmpty();
            employees.AddRange(page.Items);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        return employees;
    }

    private async Task<IReadOnlyList<Guid>> SeedEmployeesAsync(IReadOnlyList<string> names)
    {
        var employees = names
            .Select(name => Employee.Hire(
                CompanyIdentifier.New(),
                UserIdentifier.New(),
                EmployeeName.From(name),
                WorkEmail.From($"{Guid.NewGuid():N}@example.com"),
                EmployeeRole.Employee,
                EncryptedCredential.From("transient-credential")))
            .ToList();

        await using var context = fixture.CreateContext();
        context.Employees.AddRange(employees);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return employees.Select(employee => employee.Identifier.Value).ToList();
    }

    private static HireDto Hire(string email) => new("Ada Lovelace", email, "Employee", "transient-pw");

    private HttpClient ClientWithRoles(params string[] roles)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubjectHeader, Guid.NewGuid().ToString());
        if (roles.Length > 0)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, string.Join(',', roles));
        }

        return client;
    }

    private static void SeedCompany(PostgresDatabaseFixture fixture)
    {
        using var context = fixture.CreateContext();
        if (context.Set<Company>().Any())
        {
            return;
        }

        context.Add(Company.Create(CompanyName.From("Roomy Test Company")));
        context.SaveChanges();
    }

    private sealed class CapturingOutbox : IIntegrationEventOutbox
    {
        public List<IIntegrationEvent> Published { get; } = [];

        public Task SaveAndPublishAsync(
            DbContext context,
            IReadOnlyCollection<IIntegrationEvent> integrationEvents,
            CancellationToken cancellationToken)
        {
            Published.AddRange(integrationEvents);
            return context.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed record HireDto(string DisplayName, string Email, string Role, string InitialPassword);

    private sealed record HiredEmployeeDto(Guid EmployeeId, Guid UserId, string State);

    private sealed record EmployeeDto(Guid EmployeeId, string Name);

    private sealed record PageDto(EmployeeDto[] Items, string? NextCursor);

    private sealed record ErrorDto(string Code, string Message);
}
