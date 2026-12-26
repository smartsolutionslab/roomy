using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Employees;

public static class EmployeeErrors
{
    public static Error NotFailed { get; } =
        Error.Conflict("employee.not_failed", "Provisioning can only be retried after it has failed.");

    public static Error Terminal(string message) => Error.Conflict("employee.terminal", message);
}
