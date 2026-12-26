using System.ComponentModel.DataAnnotations;

namespace SmartSolutionsLab.Roomy.Organization.Api.Seeding;

public sealed class CompanyOptions
{
    public const string SectionName = "Company";

    // The other services know the company by this identifier, so it is configured and never generated.
    [Required]
    public required Guid? Id { get; init; }

    [Required]
    public required string Name { get; init; }
}
