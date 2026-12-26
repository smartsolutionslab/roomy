using Microsoft.Extensions.Configuration;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence;

namespace SmartSolutionsLab.Roomy.Organization.Infrastructure;

public static class OrganizationConnectionStringExtensions
{
    public static string GetOrganizationConnectionString(this IConfiguration configuration) =>
        configuration.GetRequiredConnectionString("organization");
}
