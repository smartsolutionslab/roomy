using SmartSolutionsLab.Roomy.Application.Contracts.Integration;

namespace SmartSolutionsLab.Roomy.Contracts.Organization;

public sealed record OfficeRenamed(
    Guid OfficeId,
    Guid CompanyId,
    string Name,
    int NameVersion,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
