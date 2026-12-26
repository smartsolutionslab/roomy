using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Application.Queries.Handlers;

public sealed class ListUsersHandler(IUserRepository users) : IQueryHandler<ListUsers, Page<User>>
{
    public async Task<Result<Page<User>>> HandleAsync(ListUsers query, CancellationToken cancellationToken) =>
        await users.GetPageAsync(query.Page, cancellationToken);
}
