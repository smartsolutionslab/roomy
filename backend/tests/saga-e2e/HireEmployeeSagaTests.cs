using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;

namespace SmartSolutionsLab.Roomy.Saga.E2ETests;

public sealed class HireEmployeeSagaTests(SagaStackFixture fixture)
{
    [Fact]
    public async Task Hiring_a_colleague_provisions_their_account_and_lets_them_sign_in()
    {
        var email = UniqueEmail();
        const string Password = "Colleague.1";

        var hired = await HireAsync("Ada Lovelace", email, "Employee", Password);

        var employee = await fixture.WaitForTerminalStateAsync(hired.EmployeeId, email, TestContext.Current.CancellationToken);
        employee.State.ShouldBe(ProvisioningState.Active);

        (await fixture.CanAuthenticateAsync(email, Password, TestContext.Current.CancellationToken)).ShouldBeTrue();
    }

    [Fact]
    public async Task Hiring_a_colleague_reaches_both_identity_and_the_attendance_directory()
    {
        const string DisplayName = "Grace Hopper";
        var email = UniqueEmail();

        var hired = await HireAsync(DisplayName, email, "Employee", "Colleague.1");

        var employee = await fixture.WaitForTerminalStateAsync(hired.EmployeeId, email, TestContext.Current.CancellationToken);
        employee.State.ShouldBe(ProvisioningState.Active);

        // identity and attendance both consume the SAME EmployeeHired off the fanout exchange. Without
        // per-service queues (#189) they share one queue and compete, so only one receives the message —
        // this asserts the employee lands in attendance's directory as well as the identity account.
        await fixture.WaitForAttendanceDirectoryAsync(hired.EmployeeId, DisplayName, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Hiring_with_an_email_that_only_keycloak_knows_fails_provisioning_without_a_half_account()
    {
        var email = UniqueEmail();
        await fixture.CreateKeycloakAccountAsync(email, TestContext.Current.CancellationToken);

        var hired = await HireAsync("Imposter", email, "Employee", "Imposter.1");

        var employee = await fixture.WaitForTerminalStateAsync(hired.EmployeeId, email, TestContext.Current.CancellationToken);
        employee.State.ShouldBe(ProvisioningState.Failed);
        employee.FailureReason.ShouldBe(ProvisioningFailureReason.EmailTaken);
    }

    [Fact]
    public async Task Hiring_the_same_email_twice_is_rejected_and_leaves_the_first_employee_active()
    {
        const string Password = "FirstHire.1";
        var email = UniqueEmail();
        var first = await HireAsync("First Hire", email, "Employee", Password);

        using var second = await PostHireAsync("Second Hire", email, "Employee", "SecondHire.1");

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var firstEmployee = await fixture.WaitForTerminalStateAsync(first.EmployeeId, email, TestContext.Current.CancellationToken);
        firstEmployee.State.ShouldBe(ProvisioningState.Active);
        (await fixture.CanAuthenticateAsync(email, Password, TestContext.Current.CancellationToken)).ShouldBeTrue();
    }

    [Fact]
    public async Task Hiring_again_with_a_corrected_password_activates_the_employee_whose_first_hire_failed()
    {
        const string CorrectedName = "Katherine Johnson";
        const string CorrectedPassword = "Corrected.1";
        var email = UniqueEmail();
        var first = await HireAsync("Bob Miller", email, "Employee", "short");
        var failed = await fixture.WaitForTerminalStateAsync(first.EmployeeId, email, TestContext.Current.CancellationToken);
        failed.State.ShouldBe(ProvisioningState.Failed);
        failed.FailureReason.ShouldBe(ProvisioningFailureReason.PasswordRejected);

        var second = await HireAsync(CorrectedName, email, "Employee", CorrectedPassword);

        second.ShouldBe(first);
        var employee = await fixture.WaitForTerminalStateAsync(second.EmployeeId, email, TestContext.Current.CancellationToken);
        employee.State.ShouldBe(ProvisioningState.Active);
        (await fixture.CanAuthenticateAsync(email, CorrectedPassword, TestContext.Current.CancellationToken)).ShouldBeTrue();
        await fixture.WaitForAttendanceDirectoryAsync(second.EmployeeId, CorrectedName, TestContext.Current.CancellationToken);
    }

    private async Task<HiredEmployee> HireAsync(string displayName, string email, string role, string password)
    {
        using var response = await PostHireAsync(displayName, email, role, password);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, $"Hire failed: {(int)response.StatusCode} {body}");

        var hired = await response.Content.ReadFromJsonAsync<HiredEmployee>(TestContext.Current.CancellationToken);
        hired.ShouldNotBeNull();
        hired.EmployeeId.ShouldNotBe(Guid.Empty);
        return hired;
    }

    private async Task<HttpResponseMessage> PostHireAsync(string displayName, string email, string role, string password)
    {
        var token = await fixture.AcquireUserTokenAsync(
            SagaStackFixture.AdminEmail, SagaStackFixture.AdminPassword, TestContext.Current.CancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Post, "employees")
        {
            Content = JsonContent.Create(new
            {
                displayName,
                email,
                role,
                initialPassword = password,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await fixture.Organization.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static string UniqueEmail() => $"colleague-{Guid.CreateVersion7():n}@example.com";

    private sealed record HiredEmployee(Guid EmployeeId, Guid UserId, string State);
}
