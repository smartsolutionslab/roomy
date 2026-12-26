using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Ports;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Application.Queries.Handlers;

public sealed class ListEmployeesHandler(IEmployeeDirectory directory)
    : IQueryHandler<ListEmployees, Page<EmployeeListItem>>
{
    public async Task<Result<Page<EmployeeListItem>>> HandleAsync(ListEmployees query, CancellationToken cancellationToken) =>
        await directory.GetAsync(query.Term, query.Page, cancellationToken);
}
