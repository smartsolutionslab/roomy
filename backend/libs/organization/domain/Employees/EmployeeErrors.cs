using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Employees;

public static class EmployeeErrors
{
    public const string NotFoundCode = "employee.not_found";
    public const string TerminalCode = "employee.terminal";

    public static Error EmailTaken(WorkEmail email) =>
        Error.Conflict("employee.email_taken", $"An employee with the work email '{email}' already exists.");

    public static Error NotFailed { get; } =
        Error.Conflict("employee.not_failed", "Provisioning can only be retried after it has failed.");

    public static Error Terminal(string message) => Error.Conflict(TerminalCode, message);
}
