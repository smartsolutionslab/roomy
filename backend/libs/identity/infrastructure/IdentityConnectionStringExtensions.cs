using Microsoft.Extensions.Configuration;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence;

namespace SmartSolutionsLab.Roomy.Identity.Infrastructure;

public static class IdentityConnectionStringExtensions
{
    public static string GetIdentityConnectionString(this IConfiguration configuration) =>
        configuration.GetRequiredConnectionString("identity");
}
