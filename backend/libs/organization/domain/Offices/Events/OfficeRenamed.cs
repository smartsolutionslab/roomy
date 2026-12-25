using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.SharedKernel;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Offices.Events;

public sealed record OfficeRenamed(
    OfficeIdentifier Office,
    CompanyIdentifier Company,
    OfficeName Name,
    NameVersion NameVersion) : IDomainEvent;
