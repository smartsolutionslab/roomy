using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Application.Queries.Handlers;

public sealed class ListOfficesHandler(IOfficeRepository offices) : IQueryHandler<ListOffices, IReadOnlyList<Office>>
{
    public async Task<Result<IReadOnlyList<Office>>> HandleAsync(ListOffices query, CancellationToken cancellationToken) =>
        Result.Success(await offices.GetAllAsync(cancellationToken));
}
