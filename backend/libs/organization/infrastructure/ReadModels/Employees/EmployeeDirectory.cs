using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Roomy.Organization.Application.Ports;
using SmartSolutionsLab.Roomy.Organization.Application.Queries;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Search;

namespace SmartSolutionsLab.Roomy.Organization.Infrastructure.ReadModels.Employees;

public sealed class EmployeeDirectory(OrganizationDbContext context) : IEmployeeDirectory
{
    // The default threshold of pg_trgm (0.6) drops a short fragment with a typo. SET LOCAL takes no parameters;
    // it ends with the transaction, so the value never leaks into another use of the pooled connection.
    private const string SetThresholdSql = "SET LOCAL pg_trgm.word_similarity_threshold = 0.3";

    public Task<Page<EmployeeListItem>> GetAsync(SearchTerm term, PageRequest request, CancellationToken cancellationToken) =>
        term.IsEmpty
            ? ListAsync(request, cancellationToken)
            : SearchAsync(term.Value, request, cancellationToken);

    private async Task<Page<EmployeeListItem>> ListAsync(PageRequest request, CancellationToken cancellationToken)
    {
        var after = request.DecodeCursor<EmployeeCursor>();
        var probeLimit = request.Limit + 1;

        var sql = after is { } cursor
            ? (FormattableString)
                $@"SELECT ""identifier"" AS ""Identifier"", ""name"" AS ""Name""
                   FROM ""employees""
                   WHERE (""name"", ""identifier"") > ({cursor.Name}, {cursor.Identifier})
                   ORDER BY ""name"", ""identifier""
                   LIMIT {probeLimit}"
            : $@"SELECT ""identifier"" AS ""Identifier"", ""name"" AS ""Name""
                 FROM ""employees""
                 ORDER BY ""name"", ""identifier""
                 LIMIT {probeLimit}";

        var rows = await context.Database.SqlQuery<EmployeeRow>(sql).ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Page<EmployeeListItem>.FromProbe(
            rows,
            request.Limit,
            row => new EmployeeListItem(EmployeeIdentifier.From(row.Identifier), EmployeeName.From(row.Name)),
            row => new EmployeeCursor(row.Name, row.Identifier));
    }

    private async Task<Page<EmployeeListItem>> SearchAsync(string query, PageRequest request, CancellationToken cancellationToken)
    {
        var after = request.DecodeCursor<EmployeeSearchCursor>();
        var probeLimit = request.Limit + 1;

        await using var transaction = await context.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        await context.Database.ExecuteSqlRawAsync(SetThresholdSql, cancellationToken)
            .ConfigureAwait(false);

        var sql = after is { } cursor
            ? (FormattableString)
                $@"SELECT * FROM (
                       SELECT ""identifier"" AS ""Identifier"", ""name"" AS ""Name"",
                              word_similarity(immutable_unaccent({query}), immutable_unaccent(""name""))::double precision AS ""Similarity""
                       FROM ""employees""
                       WHERE immutable_unaccent({query}) <% immutable_unaccent(""name"")
                   ) AS ""ranked""
                   WHERE ""Similarity"" < {cursor.Similarity}
                      OR ( ""Similarity"" = {cursor.Similarity}
                           AND (""Name"", ""Identifier"") > ({cursor.Name}, {cursor.Identifier}) )
                   ORDER BY ""Similarity"" DESC, ""Name"", ""Identifier""
                   LIMIT {probeLimit}"
            : $@"SELECT * FROM (
                     SELECT ""identifier"" AS ""Identifier"", ""name"" AS ""Name"",
                            word_similarity(immutable_unaccent({query}), immutable_unaccent(""name""))::double precision AS ""Similarity""
                     FROM ""employees""
                     WHERE immutable_unaccent({query}) <% immutable_unaccent(""name"")
                 ) AS ""ranked""
                 ORDER BY ""Similarity"" DESC, ""Name"", ""Identifier""
                 LIMIT {probeLimit}";

        var rows = await context.Database.SqlQuery<EmployeeSearchRow>(sql).ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return Page<EmployeeListItem>.FromProbe(
            rows,
            request.Limit,
            row => new EmployeeListItem(EmployeeIdentifier.From(row.Identifier), EmployeeName.From(row.Name)),
            row => new EmployeeSearchCursor(row.Similarity, row.Name, row.Identifier));
    }
}
