using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Companies;

public static class CompanyErrors
{
    public static Error NotSeeded() =>
        Error.NotFound("company.not_seeded", "No company has been seeded yet.");
}
