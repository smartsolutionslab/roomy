using SmartSolutionsLab.Roomy.Infrastructure.Messaging;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Infrastructure.Messaging;

internal static class ProvisioningReplyFailure
{
    // Surfaced as an exception because a swallowed result would silently abandon the provisioning saga (ADR-0073).
    public static Exception ToException(Error error, string step)
    {
        var message = $"{step} failed: {error.Code} — {error.Message}";

        return error.Code is EmployeeErrors.NotFoundCode or EmployeeErrors.TerminalCode
            ? new TerminalConsumerFailureException(message)
            : new InvalidOperationException(message);
    }
}
