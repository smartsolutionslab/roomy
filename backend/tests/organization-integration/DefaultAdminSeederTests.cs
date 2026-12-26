using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Api.Seeding;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

public sealed class DefaultAdminSeederTests
{
    private static DefaultAdminOptions Options() => new()
    {
        Email = "admin@roomy.local",
        DisplayName = "Default Admin",
        InitialPassword = "DevAdmin.23456",
    };

    private readonly RecordingHire hire = new();
    private readonly Recording<RetryEmployeeProvisioning> retry = new();
    private readonly Recording<ResumeEmployeeProvisioning> resume = new();

    [Fact]
    public async Task Hires_the_default_admin_as_an_administrator_when_absent()
    {
        await SeedAsync(new StubEmployees(admin: null));

        hire.Calls.ShouldBe(1);
        hire.Last.ShouldNotBeNull();
        hire.Last.Role.ShouldBe(EmployeeRole.Administrator);
        hire.Last.Email.Value.ShouldBe("admin@roomy.local");
        hire.Last.Name.Value.ShouldBe("Default Admin");
        retry.Command.ShouldBeNull();
        resume.Command.ShouldBeNull();
    }

    [Fact]
    public async Task Resumes_provisioning_when_the_admin_is_still_provisioning()
    {
        await SeedAsync(new StubEmployees(Admin()));

        var command = resume.Command.ShouldNotBeNull();
        command.Email.Value.ShouldBe("admin@roomy.local");
        command.InitialPassword.ShouldBe("DevAdmin.23456");
        hire.Calls.ShouldBe(0);
        retry.Command.ShouldBeNull();
    }

    [Fact]
    public async Task Retries_provisioning_when_it_failed_for_the_admin()
    {
        var admin = Admin();
        admin.FailProvisioning(ProvisioningFailureReason.ProviderError);

        await SeedAsync(new StubEmployees(admin));

        var command = retry.Command.ShouldNotBeNull();
        command.Email.Value.ShouldBe("admin@roomy.local");
        command.InitialPassword.ShouldBe("DevAdmin.23456");
        hire.Calls.ShouldBe(0);
        resume.Command.ShouldBeNull();
    }

    [Fact]
    public async Task Leaves_an_active_admin_alone()
    {
        var admin = Admin();
        admin.CompleteProvisioning();

        await SeedAsync(new StubEmployees(admin));

        hire.Calls.ShouldBe(0);
        retry.Command.ShouldBeNull();
        resume.Command.ShouldBeNull();
    }

    private Task SeedAsync(IEmployeeRepository employees) =>
        new DefaultAdminSeeder(employees, hire, retry, resume, Options()).SeedAsync(TestContext.Current.CancellationToken);

    private static Employee Admin() =>
        Employee.Hire(
            CompanyIdentifier.New(),
            UserIdentifier.New(),
            EmployeeName.From("Default Admin"),
            WorkEmail.From("admin@roomy.local"),
            EmployeeRole.Administrator,
            EncryptedCredential.From("first-credential"));

    private sealed class StubEmployees(Employee? admin) : IEmployeeRepository
    {
        public Task AddAsync(Employee employee, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<Result<Employee>> GetByIdentifierAsync(EmployeeIdentifier identifier, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result<Employee>> GetByWorkEmailAsync(WorkEmail email, CancellationToken cancellationToken) =>
            Task.FromResult(admin is null
                ? Result.Failure<Employee>(Error.NotFound("employee.not_found", "No employee has that work email."))
                : Result.Success(admin));

        public Task<bool> ExistsByWorkEmailAsync(WorkEmail email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class RecordingHire : ICommandHandler<HireEmployee, HiredEmployee>
    {
        public int Calls { get; private set; }
        public HireEmployee? Last { get; private set; }

        public Task<Result<HiredEmployee>> HandleAsync(HireEmployee command, CancellationToken cancellationToken)
        {
            Calls++;
            Last = command;
            return Task.FromResult(Result.Success(new HiredEmployee(EmployeeIdentifier.New(), UserIdentifier.New())));
        }
    }

    private sealed class Recording<TCommand> : ICommandHandler<TCommand>
        where TCommand : ICommand
    {
        public TCommand? Command { get; private set; }

        public Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
        {
            Command = command;
            return Task.FromResult(Result.Success());
        }
    }
}
