using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Domain;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees.Events;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Domain.Employees;

public sealed class EmployeeTests
{
    private static readonly CompanyIdentifier company = CompanyIdentifier.New();

    [Fact]
    public void Hiring_records_a_provisioning_employee_and_raises_employee_hired()
    {
        var user = UserIdentifier.New();

        var employee = Hire(user);

        employee.State.ShouldBe(ProvisioningState.Provisioning);
        employee.UserIdentifier.ShouldBe(user);
        var hired = employee.DomainEvents.OfType<EmployeeHired>().ShouldHaveSingleItem();
        hired.Employee.ShouldBe(employee.Identifier);
        hired.Company.ShouldBe(company);
        hired.User.ShouldBe(user);
        hired.Name.ShouldBe(employee.Name);
        hired.NameVersion.ShouldBe(NameVersion.Initial);
        hired.Email.ShouldBe(employee.Email);
        hired.Role.ShouldBe(EmployeeRole.Employee);
        hired.InitialCredential.Value.ShouldBe("transient-credential");
    }

    [Fact]
    public void Completing_provisioning_activates_the_employee()
    {
        var employee = Hire();

        employee.CompleteProvisioning().IsSuccess.ShouldBeTrue();

        employee.State.ShouldBe(ProvisioningState.Active);
        employee.FailureReason.ShouldBeNull();
    }

    [Fact]
    public void Completing_an_already_active_employee_is_an_idempotent_no_op()
    {
        var employee = Hire();
        employee.CompleteProvisioning();

        employee.CompleteProvisioning().IsSuccess.ShouldBeTrue();

        employee.State.ShouldBe(ProvisioningState.Active);
    }

    [Fact]
    public void Failing_provisioning_marks_the_employee_failed_with_the_reason()
    {
        var employee = Hire();

        employee.FailProvisioning(ProvisioningFailureReason.EmailTaken).IsSuccess.ShouldBeTrue();

        employee.State.ShouldBe(ProvisioningState.Failed);
        employee.FailureReason.ShouldBe(ProvisioningFailureReason.EmailTaken);
    }

    [Fact]
    public void Failing_an_already_failed_employee_is_an_idempotent_no_op()
    {
        var employee = Hire();
        employee.FailProvisioning(ProvisioningFailureReason.ProviderError);

        employee.FailProvisioning(ProvisioningFailureReason.EmailTaken).IsSuccess.ShouldBeTrue();

        employee.FailureReason.ShouldBe(ProvisioningFailureReason.ProviderError);
    }

    [Fact]
    public void An_active_employee_cannot_be_failed()
    {
        var employee = Hire();
        employee.CompleteProvisioning();

        var result = employee.FailProvisioning(ProvisioningFailureReason.EmailTaken);

        result.IsFailure.ShouldBeTrue();
        employee.State.ShouldBe(ProvisioningState.Active);
    }

    [Fact]
    public void A_failed_employee_cannot_be_activated()
    {
        var employee = Hire();
        employee.FailProvisioning(ProvisioningFailureReason.EmailTaken);

        var result = employee.CompleteProvisioning();

        result.IsFailure.ShouldBeTrue();
        employee.State.ShouldBe(ProvisioningState.Failed);
    }

    [Fact]
    public void Retrying_a_failed_employee_returns_it_to_provisioning_and_re_raises()
    {
        var user = UserIdentifier.New();
        var employee = Hire(user);
        employee.FailProvisioning(ProvisioningFailureReason.ProviderError);
        employee.ClearDomainEvents();

        employee.RetryProvisioning(EncryptedCredential.From("fresh-credential")).IsSuccess.ShouldBeTrue();

        employee.State.ShouldBe(ProvisioningState.Provisioning);
        employee.FailureReason.ShouldBeNull();
        ShouldRequestProvisioningAgain(employee, user);
    }

    [Fact]
    public void Retrying_while_an_attempt_may_still_run_is_a_conflict_and_raises_nothing()
    {
        var employee = Hire();
        employee.ClearDomainEvents();

        var result = employee.RetryProvisioning(EncryptedCredential.From("fresh-credential"));

        ShouldBeNotFailedConflict(result);
        employee.State.ShouldBe(ProvisioningState.Provisioning);
        employee.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Retrying_an_active_employee_is_a_conflict_and_raises_nothing()
    {
        var employee = Hire();
        employee.CompleteProvisioning();
        employee.ClearDomainEvents();

        var result = employee.RetryProvisioning(EncryptedCredential.From("fresh-credential"));

        ShouldBeNotFailedConflict(result);
        employee.State.ShouldBe(ProvisioningState.Active);
        employee.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Hiring_a_failed_employee_again_takes_over_the_new_details_and_requests_provisioning_for_the_same_employee()
    {
        var user = UserIdentifier.New();
        var employee = Hire(user);
        var identifier = employee.Identifier;
        employee.FailProvisioning(ProvisioningFailureReason.PasswordRejected);
        employee.ClearDomainEvents();

        var result = employee.HireAgain(EmployeeName.From("Grace Hopper"), EmployeeRole.Administrator, EncryptedCredential.From("fresh-credential"));

        result.IsSuccess.ShouldBeTrue();
        employee.State.ShouldBe(ProvisioningState.Provisioning);
        employee.FailureReason.ShouldBeNull();
        employee.NameVersion.ShouldBe(NameVersion.From(1));
        employee.DomainEvents.ShouldHaveSingleItem().ShouldBe(new EmployeeHired(
            identifier,
            company,
            user,
            EmployeeName.From("Grace Hopper"),
            NameVersion.From(1),
            WorkEmail.From("ada@example.com"),
            EmployeeRole.Administrator,
            EncryptedCredential.From("fresh-credential")));
    }

    [Theory]
    [InlineData(ProvisioningState.Provisioning)]
    [InlineData(ProvisioningState.Active)]
    public void Hiring_an_employee_again_who_has_not_failed_is_a_conflict_and_changes_nothing(ProvisioningState state)
    {
        var employee = Hire();
        if (state == ProvisioningState.Active) employee.CompleteProvisioning();
        employee.ClearDomainEvents();

        var result = employee.HireAgain(EmployeeName.From("Grace Hopper"), EmployeeRole.Administrator, EncryptedCredential.From("fresh-credential"));

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("employee.email_taken");
        result.Error.Type.ShouldBe(ErrorType.Conflict);
        employee.State.ShouldBe(state);
        employee.Name.ShouldBe(EmployeeName.From("Ada Lovelace"));
        employee.Role.ShouldBe(EmployeeRole.Employee);
        employee.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Resuming_a_provisioning_employee_re_raises_employee_hired()
    {
        var user = UserIdentifier.New();
        var employee = Hire(user);
        employee.ClearDomainEvents();

        employee.ResumeProvisioning(EncryptedCredential.From("fresh-credential")).IsSuccess.ShouldBeTrue();

        employee.State.ShouldBe(ProvisioningState.Provisioning);
        ShouldRequestProvisioningAgain(employee, user);
    }

    [Fact]
    public void Resuming_an_active_employee_is_a_conflict_and_raises_nothing()
    {
        var employee = Hire();
        employee.CompleteProvisioning();
        employee.ClearDomainEvents();

        var result = employee.ResumeProvisioning(EncryptedCredential.From("fresh-credential"));

        result.Error.Code.ShouldBe("employee.terminal");
        employee.State.ShouldBe(ProvisioningState.Active);
        employee.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Resuming_a_failed_employee_is_a_conflict_and_raises_nothing()
    {
        var employee = Hire();
        employee.FailProvisioning(ProvisioningFailureReason.EmailTaken);
        employee.ClearDomainEvents();

        var result = employee.ResumeProvisioning(EncryptedCredential.From("fresh-credential"));

        result.Error.Code.ShouldBe("employee.terminal");
        employee.State.ShouldBe(ProvisioningState.Failed);
        employee.DomainEvents.ShouldBeEmpty();
    }

    private static void ShouldRequestProvisioningAgain(Employee employee, UserIdentifier user)
    {
        var hired = employee.DomainEvents.OfType<EmployeeHired>().ShouldHaveSingleItem();
        hired.Employee.ShouldBe(employee.Identifier);
        hired.Company.ShouldBe(company);
        hired.User.ShouldBe(user);
        hired.Name.ShouldBe(employee.Name);
        hired.NameVersion.ShouldBe(NameVersion.Initial);
        hired.Email.ShouldBe(employee.Email);
        hired.Role.ShouldBe(EmployeeRole.Employee);
        hired.InitialCredential.Value.ShouldBe("fresh-credential");
    }

    private static void ShouldBeNotFailedConflict(Result result)
    {
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("employee.not_failed");
        result.Error.Type.ShouldBe(ErrorType.Conflict);
    }

    private static Employee Hire(UserIdentifier? user = null) =>
        Employee.Hire(
            company,
            user ?? UserIdentifier.New(),
            EmployeeName.From("Ada Lovelace"),
            WorkEmail.From("ada@example.com"),
            EmployeeRole.Employee,
            EncryptedCredential.From("transient-credential"));
}
