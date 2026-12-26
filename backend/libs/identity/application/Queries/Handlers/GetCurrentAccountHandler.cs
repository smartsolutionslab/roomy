using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Application.Queries.Handlers;

public sealed class GetCurrentAccountHandler(IUserRepository users) : IQueryHandler<GetCurrentAccount, User>
{
    public Task<Result<User>> HandleAsync(GetCurrentAccount query, CancellationToken cancellationToken) =>
        users.GetByKeycloakSubjectAsync(query.Subject, cancellationToken);
}
