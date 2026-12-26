using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence.EfCore;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Infrastructure.Persistence;

public sealed class UserRepository(IdentityDbContext context) : IUserRepository
{
    public Task<Result<User>> GetByIdentifierAsync(UserIdentifier identifier, CancellationToken cancellationToken) =>
        context.Users.SingleOrNotFoundAsync(
            candidate => candidate.Identifier == identifier,
            UserErrors.NotFound(identifier),
            cancellationToken);

    public Task<Result<User>> GetByKeycloakSubjectAsync(KeycloakSubjectIdentifier subject, CancellationToken cancellationToken) =>
        context.Users.SingleOrNotFoundAsync(
            candidate => candidate.KeycloakSubjectIdentifier == subject,
            UserErrors.NotFound(subject),
            cancellationToken);

    public async Task<Page<User>> GetPageAsync(PageRequest request, CancellationToken cancellationToken)
    {
        var after = request.DecodeCursor<UserCursor>();

        var probeLimit = request.Limit + 1;
        var rows = after is { } cursor
            ? await context.Users
                .FromSql($@"SELECT * FROM ""users"" WHERE ""email"" > {cursor.Email} ORDER BY ""email"" LIMIT {probeLimit}")
                .AsNoTracking()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false)
            : await context.Users
                .FromSql($@"SELECT * FROM ""users"" ORDER BY ""email"" LIMIT {probeLimit}")
                .AsNoTracking()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

        return Page<User>.FromProbe(rows, request.Limit, row => row, row => new UserCursor(row.Email.Value));
    }

    public Task AddAsync(User user, CancellationToken cancellationToken)
    {
        context.Users.Add(user);
        return Task.CompletedTask;
    }
}
