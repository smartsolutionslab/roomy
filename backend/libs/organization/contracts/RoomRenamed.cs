using SmartSolutionsLab.Roomy.Application.Contracts.Integration;

namespace SmartSolutionsLab.Roomy.Contracts.Organization;

public sealed record RoomRenamed(
    Guid RoomId,
    Guid OfficeId,
    Guid CompanyId,
    string Name,
    int Capacity,
    int NameVersion,
    DateTimeOffset OccurredAt) : IIntegrationEvent;
