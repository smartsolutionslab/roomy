using SmartSolutionsLab.Roomy.Organization.Application.Queries;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Search;

namespace SmartSolutionsLab.Roomy.Organization.Application.Ports;

public interface IEmployeeDirectory
{
    Task<Page<EmployeeListItem>> GetAsync(
        SearchTerm term,
        PageRequest request,
        CancellationToken cancellationToken);
}
