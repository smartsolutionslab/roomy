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

public sealed class HireEmployeeTests
{
    private static readonly Company company = Company.Create(CompanyName.From("Acme"));

    [Fact]
    public async Task Hiring_records_a_provisioning_employee_under_the_seeded_company_and_commits()
    {
        var saved = new List<Employee>();
        var employees = Substitute.For<IEmployeeRepository>();
        _ = employees.AddAsync(Arg.Do<Employee>(saved.Add), Arg.Any<CancellationToken>());
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new HireEmployeeHandler(SeededCompany(), employees, EncryptingTo("encrypted-pw"), unitOfWork);

        var result = await handler.HandleAsync(
            new HireEmployee(
                EmployeeName.From("Ada"),
                WorkEmail.From("ada@example.com"),
                EmployeeRole.Employee, "pw"),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Employee.Value.ShouldNotBe(Guid.Empty);
        result.Value.User.Value.ShouldNotBe(Guid.Empty);
        var employee = saved.ShouldHaveSingleItem();
        employee.CompanyIdentifier.ShouldBe(company.Identifier);
        employee.UserIdentifier.ShouldBe(result.Value.User);
        employee.State.ShouldBe(ProvisioningState.Provisioning);
        employee.DomainEvents.OfType<EmployeeHired>().ShouldHaveSingleItem()
            .InitialCredential.ShouldBe(EncryptedCredential.From("encrypted-pw"));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_user_registered_ack_activates_the_employee()
    {
        var employee = Hire();
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByIdentifierAsync(Arg.Any<EmployeeIdentifier>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(employee));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new CompleteEmployeeProvisioningHandler(employees, unitOfWork);

        var result = await handler.HandleAsync(new CompleteEmployeeProvisioning(employee.Identifier), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        employee.State.ShouldBe(ProvisioningState.Active);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_provisioning_failed_ack_compensates_the_employee()
    {
        var employee = Hire();
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByIdentifierAsync(Arg.Any<EmployeeIdentifier>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(employee));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new FailEmployeeProvisioningHandler(employees, unitOfWork);

        var result = await handler.HandleAsync(
            new FailEmployeeProvisioning(employee.Identifier, ProvisioningFailureReason.EmailTaken),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        employee.State.ShouldBe(ProvisioningState.Failed);
        employee.FailureReason.ShouldBe(ProvisioningFailureReason.EmailTaken);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_ack_for_an_unknown_employee_is_not_found()
    {
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByIdentifierAsync(Arg.Any<EmployeeIdentifier>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<Employee>(Error.NotFound("employee.not_found", "No employee has that identifier.")));
        var handler = new CompleteEmployeeProvisioningHandler(employees, Substitute.For<IUnitOfWork>());

        var result = await handler.HandleAsync(new CompleteEmployeeProvisioning(EmployeeIdentifier.New()), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task Hiring_before_a_company_is_seeded_fails_and_nothing_is_persisted()
    {
        var companies = Substitute.For<ICompanyRepository>();
        companies.GetSeededAsync(Arg.Any<CancellationToken>())
            .Returns(Result.Failure<Company>(Error.NotFound("company.not_seeded", "No company has been seeded yet.")));
        var employees = Substitute.For<IEmployeeRepository>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new HireEmployeeHandler(companies, employees, EncryptingTo("encrypted-pw"), unitOfWork);

        var result = await handler.HandleAsync(
            new HireEmployee(
                EmployeeName.From("Ada"),
                WorkEmail.From("ada@example.com"),
                EmployeeRole.Employee, "pw"),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("company.not_seeded");
        await employees.DidNotReceive().AddAsync(Arg.Any<Employee>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_late_user_registered_ack_does_not_activate_a_failed_employee()
    {
        var employee = Hire();
        employee.FailProvisioning(ProvisioningFailureReason.EmailTaken);
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByIdentifierAsync(employee.Identifier, Arg.Any<CancellationToken>())
            .Returns(Result.Success(employee));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new CompleteEmployeeProvisioningHandler(employees, unitOfWork);

        var result = await handler.HandleAsync(
            new CompleteEmployeeProvisioning(employee.Identifier),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("employee.terminal");
        employee.State.ShouldBe(ProvisioningState.Failed);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_late_provisioning_failed_ack_does_not_fail_an_active_employee()
    {
        var employee = Hire();
        employee.CompleteProvisioning();
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByIdentifierAsync(employee.Identifier, Arg.Any<CancellationToken>())
            .Returns(Result.Success(employee));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new FailEmployeeProvisioningHandler(employees, unitOfWork);

        var result = await handler.HandleAsync(
            new FailEmployeeProvisioning(employee.Identifier, ProvisioningFailureReason.EmailTaken),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("employee.terminal");
        employee.State.ShouldBe(ProvisioningState.Active);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_provisioning_failed_ack_for_an_unknown_employee_is_not_found_and_nothing_is_committed()
    {
        var employees = Substitute.For<IEmployeeRepository>();
        employees.GetByIdentifierAsync(Arg.Any<EmployeeIdentifier>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<Employee>(Error.NotFound("employee.not_found", "No employee has that identifier.")));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new FailEmployeeProvisioningHandler(employees, unitOfWork);

        var result = await handler.HandleAsync(
            new FailEmployeeProvisioning(EmployeeIdentifier.New(), ProvisioningFailureReason.EmailTaken),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("employee.not_found");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static Employee Hire() =>
        Employee.Hire(
            company.Identifier,
            UserIdentifier.New(),
            EmployeeName.From("Ada"),
            WorkEmail.From("ada@example.com"),
            EmployeeRole.Employee, EncryptedCredential.From("pw"));

    private static ICompanyRepository SeededCompany()
    {
        var companies = Substitute.For<ICompanyRepository>();
        companies.GetSeededAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(company));
        return companies;
    }

    private static IInitialCredentialEncryptor EncryptingTo(string ciphertext)
    {
        var encryptor = Substitute.For<IInitialCredentialEncryptor>();
        encryptor.Encrypt(Arg.Any<string>()).Returns(EncryptedCredential.From(ciphertext));
        return encryptor;
    }
}
