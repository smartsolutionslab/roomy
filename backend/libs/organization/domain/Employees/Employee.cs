using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees.Events;
using SmartSolutionsLab.Roomy.SharedKernel;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Employees;

public sealed class Employee : Aggregate
{
    private Employee(
        EmployeeIdentifier identifier,
        CompanyIdentifier companyIdentifier,
        UserIdentifier userIdentifier,
        EmployeeName name,
        WorkEmail email,
        EmployeeRole role)
    {
        Identifier = identifier;
        CompanyIdentifier = companyIdentifier;
        UserIdentifier = userIdentifier;
        Name = name;
        Email = email;
        Role = role;
        State = ProvisioningState.Provisioning;
    }

    public EmployeeIdentifier Identifier { get; }
    public CompanyIdentifier CompanyIdentifier { get; }
    public UserIdentifier UserIdentifier { get; }
    public EmployeeName Name { get; private set; }
    public NameVersion NameVersion { get; private set; } = NameVersion.Initial;
    public WorkEmail Email { get; private set; }
    public EmployeeRole Role { get; private set; }
    public ProvisioningState State { get; private set; }
    public ProvisioningFailureReason? FailureReason { get; private set; }

    public static Employee Hire(
        CompanyIdentifier company,
        UserIdentifier user,
        EmployeeName name,
        WorkEmail email,
        EmployeeRole role,
        EncryptedCredential initialCredential)
    {
        var employee = new Employee(EmployeeIdentifier.New(), company, user, name, email, role);
        employee.RaiseDomainEvent(new EmployeeHired(
            employee.Identifier,
            company,
            user,
            name,
            employee.NameVersion,
            email,
            role,
            initialCredential));
        return employee;
    }

    public Result CompleteProvisioning()
    {
        if (State == ProvisioningState.Active) return Result.Success();

        if (State == ProvisioningState.Failed) return EmployeeErrors.Terminal("A failed employee cannot be activated.");

        State = ProvisioningState.Active;
        return Result.Success();
    }

    public Result FailProvisioning(ProvisioningFailureReason reason)
    {
        if (State == ProvisioningState.Failed) return Result.Success();

        if (State == ProvisioningState.Active) return EmployeeErrors.Terminal("An active employee cannot be failed.");

        State = ProvisioningState.Failed;
        FailureReason = reason;
        return Result.Success();
    }

    public Result RetryProvisioning(EncryptedCredential initialCredential)
    {
        if (State != ProvisioningState.Failed) return EmployeeErrors.NotFailed;

        State = ProvisioningState.Provisioning;
        FailureReason = null;
        RequestProvisioning(initialCredential);
        return Result.Success();
    }

    public Result HireAgain(EmployeeName name, EmployeeRole role, EncryptedCredential initialCredential)
    {
        if (State != ProvisioningState.Failed) return EmployeeErrors.EmailTaken(Email);

        Name = name;
        NameVersion = NameVersion.Next();
        Role = role;
        return RetryProvisioning(initialCredential);
    }

    public Result ResumeProvisioning(EncryptedCredential initialCredential)
    {
        if (State != ProvisioningState.Provisioning) return EmployeeErrors.Terminal("Provisioning has already finished for this employee.");

        RequestProvisioning(initialCredential);
        return Result.Success();
    }

    private void RequestProvisioning(EncryptedCredential initialCredential) =>
        RaiseDomainEvent(new EmployeeHired(
            Identifier,
            CompanyIdentifier,
            UserIdentifier,
            Name,
            NameVersion,
            Email,
            Role,
            initialCredential));
}
