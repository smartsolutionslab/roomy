using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;

namespace SmartSolutionsLab.Roomy.Organization.Api.Seeding;

public sealed class CompanySeeder(
    ICompanyRepository companies,
    OrganizationDbContext dbContext,
    CompanyOptions options,
    ILogger<CompanySeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var configured = CompanyIdentifier.From(options.Id!.Value);

        var existing = await companies.GetSeededAsync(cancellationToken);
        if (existing.IsSuccess)
        {
            WarnAboutAnotherIdentifier(existing.Value.Identifier, configured);
            return;
        }

        await companies.AddAsync(Company.Create(configured, CompanyName.From(options.Name)), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private void WarnAboutAnotherIdentifier(CompanyIdentifier existing, CompanyIdentifier configured)
    {
        if (existing == configured) return;

        logger.LogWarning(
            "The company in the database has the identifier {Existing}, but 'Company:Id' is {Configured}. "
            + "Offices of this company cannot be booked while 'Attendance:CompanyId' names another one.",
            existing.Value,
            configured.Value);
    }
}
