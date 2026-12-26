using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Application.Queries.Handlers;

public sealed class GetUserHandler(IUserRepository users) : IQueryHandler<GetUser, User>
{
    public Task<Result<User>> HandleAsync(GetUser query, CancellationToken cancellationToken) =>
        users.GetByIdentifierAsync(query.User, cancellationToken);
}
