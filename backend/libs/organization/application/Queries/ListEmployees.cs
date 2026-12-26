using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Search;

namespace SmartSolutionsLab.Roomy.Organization.Application.Queries;

public sealed record ListEmployees(SearchTerm Term, PageRequest Page) : IQuery<Page<EmployeeListItem>>;
