using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Integration;
using SmartSolutionsLab.Roomy.Infrastructure.Messaging;
using SmartSolutionsLab.Roomy.Organization.Api;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

public sealed class EmployeeEndpointsTests : IClassFixture<PostgresDatabaseFixture>, IDisposable
{
    private readonly PostgresDatabaseFixture fixture;
    private readonly WebApplicationFactory<OrganizationApiHost> app;
    private readonly CapturingOutbox outbox = new(saveChanges: true);

    public EmployeeEndpointsTests(PostgresDatabaseFixture fixture)
    {
        this.fixture = fixture;
        SeedCompany(fixture);

        app = new WebApplicationFactory<OrganizationApiHost>().WithWebHostBuilder(webHost => webHost
            .UseOrganizationSettings(fixture.ConnectionString)
            .UseTestCredentialEncryption()
            .WithoutHostedServices()
            .WithTestAuthentication()
            .ConfigureTestServices(services => services
                .RemoveAll<IIntegrationEventOutbox>()
                .AddSingleton<IIntegrationEventOutbox>(outbox)));
    }

    [Fact]
    public async Task An_administrator_hires_a_colleague_and_gets_202_provisioning()
    {
        var response = await ClientWithRoles("administrator")
            .PostAsJsonAsync("/employees", Hire(UniqueEmail()), TestContext.Current.CancellationToken);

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
            .PostAsJsonAsync("/employees", Hire(UniqueEmail()), TestContext.Current.CancellationToken);

        var hired = outbox.Published
            .OfType<SmartSolutionsLab.Roomy.Contracts.Organization.EmployeeHired>()
            .ShouldHaveSingleItem();
        hired.EncryptedInitialPassword.ShouldNotBe("transient-pw");
        hired.EncryptedInitialPassword.ShouldNotContain("transient-pw");
    }

    [Theory]
    [InlineData(ProvisioningState.Provisioning)]
    [InlineData(ProvisioningState.Active)]
    public async Task Hiring_with_the_email_of_an_employee_who_has_not_failed_is_rejected_as_taken_and_changes_nothing(ProvisioningState state)
    {
        var email = UniqueEmail();
        var existing = await SeedEmployeeAsync(email, state);

        var response = await ClientWithRoles("administrator").PostAsJsonAsync(
            "/employees", Hire(email.ToUpperInvariant()), TestContext.Current.CancellationToken);

        await ShouldBeRejectedAsTakenAsync(response, email);
        outbox.Published.ShouldBeEmpty();
        var employee = await GetByWorkEmailAsync(email);
        employee.Identifier.ShouldBe(existing.Identifier);
        employee.Name.ShouldBe(existing.Name);
        employee.State.ShouldBe(state);
    }

    [Fact]
    public async Task Hiring_with_the_email_of_a_failed_employee_starts_a_new_attempt_for_them_with_the_new_details()
    {
        var email = UniqueEmail();
        var failed = await SeedEmployeeAsync(email, ProvisioningState.Failed);

        var response = await ClientWithRoles("administrator").PostAsJsonAsync(
            "/employees",
            new HireDto("Grace Hopper", email.ToUpperInvariant(), "Administrator", "corrected-pw"),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await response.Content.ReadFromJsonAsync<HiredEmployeeDto>(TestContext.Current.CancellationToken))
            .ShouldBe(new HiredEmployeeDto(failed.Identifier.Value, failed.UserIdentifier.Value, "Provisioning"));

        var employee = await GetByWorkEmailAsync(email);
        employee.Identifier.ShouldBe(failed.Identifier);
        employee.Name.ShouldBe(EmployeeName.From("Grace Hopper"));
        employee.Role.ShouldBe(EmployeeRole.Administrator);
        employee.State.ShouldBe(ProvisioningState.Provisioning);
        employee.FailureReason.ShouldBeNull();

        var hired = outbox.Published.ShouldHaveSingleItem().ShouldBeOfType<SmartSolutionsLab.Roomy.Contracts.Organization.EmployeeHired>();
        hired.EmployeeId.ShouldBe(failed.Identifier.Value);
        hired.UserId.ShouldBe(failed.UserIdentifier.Value);
        hired.Email.ShouldBe(email);
        hired.DisplayName.ShouldBe("Grace Hopper");
        hired.NameVersion.ShouldBe(1);
        hired.Role.ShouldBe(SmartSolutionsLab.Roomy.Contracts.Organization.HiredRole.Administrator);
    }

    [Fact]
    public async Task Of_two_simultaneous_hires_with_the_same_email_the_second_is_rejected_as_taken()
    {
        var email = UniqueEmail();

        var responses = await HireTwiceAtOnceAsync(email);

        responses.Select(response => response.StatusCode).ShouldBe([HttpStatusCode.Accepted, HttpStatusCode.Conflict], ignoreOrder: true);
        await ShouldBeRejectedAsTakenAsync(responses.Single(response => response.StatusCode == HttpStatusCode.Conflict), email);
        (await GetByWorkEmailAsync(email)).State.ShouldBe(ProvisioningState.Provisioning);
    }

    [Fact]
    public async Task Of_two_simultaneous_hires_with_the_email_of_a_failed_employee_only_one_starts_an_attempt()
    {
        var email = UniqueEmail();
        await SeedEmployeeAsync(email, ProvisioningState.Failed);

        var responses = await HireTwiceAtOnceAsync(email);

        responses.Select(response => response.StatusCode).ShouldBe([HttpStatusCode.Accepted, HttpStatusCode.Conflict], ignoreOrder: true);
        var error = await responses.Single(response => response.StatusCode == HttpStatusCode.Conflict)
            .Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken);
        error.ShouldNotBeNull().Code.ShouldBe("concurrent_change");
    }

    [Fact]
    public async Task A_violation_of_another_unique_constraint_is_not_reported_as_a_taken_email()
    {
        using var contested = AppWithOutbox<UserIdentifierUsedMeanwhileOutbox>();

        var response = await ClientWithRoles(contested, "administrator")
            .PostAsJsonAsync("/employees", Hire(UniqueEmail()), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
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
    [InlineData("", "ada@example.com", "Employee", "pw", "displayName")]
    [InlineData("Ada", "not-an-email", "Employee", "pw", "email")]
    [InlineData("Ada", "ada@example.com", "Wizard", "pw", "role")]
    [InlineData("Ada", "ada@example.com", "Employee", "", "initialPassword")]
    public async Task An_invalid_hire_is_rejected_with_400_and_names_the_field(string name, string email, string role, string password, string field)
    {
        var response = await ClientWithRoles("administrator").PostAsJsonAsync(
            "/employees",
            new HireDto(name, email, role, password),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken);
        error.ShouldNotBeNull().Code.ShouldBe("bad_request");
        error.Field.ShouldBe(field);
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

    private static string UniqueEmail() => $"colleague-{Guid.CreateVersion7():n}@example.com";

    private static async Task ShouldBeRejectedAsTakenAsync(HttpResponseMessage response, string email)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken))
            .ShouldBe(new ErrorDto("employee.email_taken", $"An employee with the work email '{email}' already exists."));
    }

    private async Task<HttpResponseMessage[]> HireTwiceAtOnceAsync(string email)
    {
        using var simultaneous = AppWithOutbox<BothPastTheCheckOutbox>();
        var administrator = ClientWithRoles(simultaneous, "administrator");

        return await Task.WhenAll(
            administrator.PostAsJsonAsync("/employees", Hire(email), TestContext.Current.CancellationToken),
            administrator.PostAsJsonAsync("/employees", Hire(email), TestContext.Current.CancellationToken));
    }

    private async Task<Employee> SeedEmployeeAsync(string email, ProvisioningState state)
    {
        var employee = Employee.Hire(
            CompanyIdentifier.New(),
            UserIdentifier.New(),
            EmployeeName.From("Ada King"),
            WorkEmail.From(email),
            EmployeeRole.Employee,
            EncryptedCredential.From("transient-credential"));
        if (state == ProvisioningState.Active) employee.CompleteProvisioning();
        if (state == ProvisioningState.Failed) employee.FailProvisioning(ProvisioningFailureReason.PasswordRejected);

        await using var context = fixture.CreateContext();
        context.Employees.Add(employee);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return employee;
    }

    private async Task<Employee> GetByWorkEmailAsync(string email)
    {
        await using var context = fixture.CreateContext();
        var found = await new EmployeeRepository(context).GetByWorkEmailAsync(WorkEmail.From(email), TestContext.Current.CancellationToken);
        found.IsSuccess.ShouldBeTrue();
        return found.Value;
    }

    private WebApplicationFactory<OrganizationApiHost> AppWithOutbox<TOutbox>()
        where TOutbox : class, IIntegrationEventOutbox =>
        app.WithWebHostBuilder(webHost => webHost.ConfigureTestServices(services =>
        {
            services.RemoveAll<IIntegrationEventOutbox>();
            services.AddSingleton<IIntegrationEventOutbox, TOutbox>();
        }));

    private HttpClient ClientWithRoles(params string[] roles) => ClientWithRoles(app, roles);

    private static HttpClient ClientWithRoles(WebApplicationFactory<OrganizationApiHost> host, params string[] roles) =>
        host.CreateClient().AuthenticateAs(Guid.NewGuid(), roles);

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

    private sealed class UserIdentifierUsedMeanwhileOutbox : IIntegrationEventOutbox
    {
        public async Task SaveAndPublishAsync(DbContext context, IReadOnlyCollection<IIntegrationEvent> integrationEvents, CancellationToken cancellationToken)
        {
            var hired = integrationEvents.OfType<SmartSolutionsLab.Roomy.Contracts.Organization.EmployeeHired>().Single();
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO employees (identifier, company_identifier, user_identifier, name, email, role, state) VALUES ({hired.UserId}, {hired.UserId}, {hired.UserId}, 'Grace', {UniqueEmail()}, 'Employee', 'Active')",
                cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed record HireDto(string DisplayName, string Email, string Role, string InitialPassword);

    private sealed record HiredEmployeeDto(Guid EmployeeId, Guid UserId, string State);

    private sealed record EmployeeDto(Guid EmployeeId, string Name);

    private sealed record PageDto(EmployeeDto[] Items, string? NextCursor);

    private sealed record ErrorDto(string Code, string Message, string? Field = null);
}
