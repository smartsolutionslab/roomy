using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Api.Seeding;

// Bootstraps the seeded administrator as a first-class employee. Organization is the single
// account-creation entry point (ADR-0025/ADR-0059): hiring the admin here drives the existing saga,
// which provisions the identity User (admin role) + Keycloak and the attendance directory row, so an
// administrator can reserve and view their own reservations. Converges on a usable admin — hires when
// absent, and re-drives provisioning on each startup when the admin exists but is not yet active (a
// no-op once active), so a stuck admin recovers rather than being locked out (ADR-0025). A lost first
// attempt looks the same as a running one, so an admin still provisioning is resumed either way (spec 045).
public sealed class DefaultAdminSeeder(
    IEmployeeRepository employees,
    ICommandHandler<HireEmployee, HiredEmployee> hireEmployee,
    ICommandHandler<RetryEmployeeProvisioning> retryProvisioning,
    ICommandHandler<ResumeEmployeeProvisioning> resumeProvisioning,
    DefaultAdminOptions options)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var email = WorkEmail.From(options.Email);

        var admin = await employees.GetByWorkEmailAsync(email, cancellationToken);
        if (admin.IsSuccess)
        {
            var provisioning = await ConvergeAsync(admin.Value, cancellationToken);
            if (provisioning.IsFailure) throw new InvalidOperationException($"DefaultAdmin re-provisioning failed: {provisioning.Error.Code} — {provisioning.Error.Message}");

            return;
        }

        var command = new HireEmployee(
            EmployeeName.From(options.DisplayName),
            email,
            EmployeeRole.Administrator,
            options.InitialPassword);

        var result = await hireEmployee.HandleAsync(command, cancellationToken);
        if (result.IsFailure) throw new InvalidOperationException($"DefaultAdmin seeding failed: {result.Error.Code} — {result.Error.Message}");
    }

    private async Task<Result> ConvergeAsync(Employee admin, CancellationToken cancellationToken) => admin.State switch
    {
        ProvisioningState.Failed =>
            await retryProvisioning.HandleAsync(new RetryEmployeeProvisioning(admin.Email, options.InitialPassword), cancellationToken),
        ProvisioningState.Provisioning =>
            await resumeProvisioning.HandleAsync(new ResumeEmployeeProvisioning(admin.Email, options.InitialPassword), cancellationToken),
        _ => Result.Success(),
    };
}
