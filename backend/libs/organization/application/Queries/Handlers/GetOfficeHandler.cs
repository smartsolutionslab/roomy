using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Application.Queries.Handlers;

public sealed class GetOfficeHandler(IOfficeRepository offices) : IQueryHandler<GetOffice, Office>
{
    public Task<Result<Office>> HandleAsync(GetOffice query, CancellationToken cancellationToken) =>
        offices.GetByIdentifierAsync(query.Office, cancellationToken);
}
