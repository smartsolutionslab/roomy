using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Application.Commands.Handlers;
using SmartSolutionsLab.Roomy.Organization.Application.Ports;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees.Events;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Features;

public sealed class RetryEmployeeProvisioningTests
{
    private static readonly WorkEmail email = WorkEmail.From("admin@example.com");

    [Fact]
    public async Task Retrying_a_failed_employee_requests_provisioning_again_for_the_same_employee_and_commits()
    {
        var employee = Hired();
        employee.FailProvisioning(ProvisioningFailureReason.ProviderError);
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RetryEmployeeProvisioningHandler(Holding(employee), Encrypting("fresh-pw", "encrypted-pw"), unitOfWork);

        var result = await handler.HandleAsync(new RetryEmployeeProvisioning(email, "fresh-pw"), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        employee.State.ShouldBe(ProvisioningState.Provisioning);
        var request = employee.DomainEvents.OfType<EmployeeHired>().ShouldHaveSingleItem();
        request.Employee.ShouldBe(employee.Identifier);
        request.User.ShouldBe(employee.UserIdentifier);
        request.InitialCredential.ShouldBe(EncryptedCredential.From("encrypted-pw"));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retrying_while_an_attempt_may_still_run_is_a_conflict_and_nothing_is_committed()
    {
        var employee = Hired();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RetryEmployeeProvisioningHandler(Holding(employee), Encrypting("fresh-pw", "encrypted-pw"), unitOfWork);

        var result = await handler.HandleAsync(new RetryEmployeeProvisioning(email, "fresh-pw"), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("employee.not_failed");
        employee.DomainEvents.ShouldBeEmpty();
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resuming_a_provisioning_employee_requests_provisioning_again_for_the_same_employee_and_commits()
    {
        var employee = Hired();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new ResumeEmployeeProvisioningHandler(Holding(employee), Encrypting("fresh-pw", "encrypted-pw"), unitOfWork);

        var result = await handler.HandleAsync(new ResumeEmployeeProvisioning(email, "fresh-pw"), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        var request = employee.DomainEvents.OfType<EmployeeHired>().ShouldHaveSingleItem();
        request.Employee.ShouldBe(employee.Identifier);
        request.User.ShouldBe(employee.UserIdentifier);
        request.InitialCredential.ShouldBe(EncryptedCredential.From("encrypted-pw"));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resuming_an_active_employee_is_a_conflict_and_nothing_is_committed()
    {
        var employee = Hired();
        employee.CompleteProvisioning();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new ResumeEmployeeProvisioningHandler(Holding(employee), Encrypting("fresh-pw", "encrypted-pw"), unitOfWork);

        var result = await handler.HandleAsync(new ResumeEmployeeProvisioning(email, "fresh-pw"), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("employee.terminal");
        employee.DomainEvents.ShouldBeEmpty();
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resuming_an_unknown_employee_is_not_found_and_nothing_is_committed()
    {
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByWorkEmailAsync(Arg.Any<WorkEmail>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<Employee>(Error.NotFound("employee.not_found", "No employee has that work email.")));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new ResumeEmployeeProvisioningHandler(employees, Encrypting("fresh-pw", "encrypted-pw"), unitOfWork);

        var result = await handler.HandleAsync(new ResumeEmployeeProvisioning(email, "fresh-pw"), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("employee.not_found");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retrying_an_unknown_employee_is_not_found_and_nothing_is_committed()
    {
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByWorkEmailAsync(Arg.Any<WorkEmail>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<Employee>(Error.NotFound("employee.not_found", "No employee has that work email.")));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RetryEmployeeProvisioningHandler(employees, Encrypting("fresh-pw", "encrypted-pw"), unitOfWork);

        var result = await handler.HandleAsync(new RetryEmployeeProvisioning(email, "fresh-pw"), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("employee.not_found");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static Employee Hired()
    {
        var employee = Employee.Hire(
            CompanyIdentifier.New(),
            UserIdentifier.New(),
            EmployeeName.From("Default Admin"),
            email,
            EmployeeRole.Administrator,
            EncryptedCredential.From("first-credential"));
        employee.ClearDomainEvents();
        return employee;
    }

    private static IEmployeeRepository Holding(Employee employee)
    {
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByWorkEmailAsync(employee.Email, Arg.Any<CancellationToken>()).Returns(Result.Success(employee));
        return employees;
    }

    private static IInitialCredentialEncryptor Encrypting(string password, string ciphertext)
    {
        var encryptor = Substitute.For<IInitialCredentialEncryptor>();
        encryptor.Encrypt(password).Returns(EncryptedCredential.From(ciphertext));
        return encryptor;
    }
}
