using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence.EfCore;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.SharedKernel.Results;
using SmartSolutionsLab.Roomy.Web.Http;

namespace SmartSolutionsLab.Roomy.Organization.Api;

internal sealed class UniqueIndexViolationExceptionHandler : IExceptionHandler
{
    private static readonly string officeNameIndex = SnakeCaseNamingConvention.ToSnakeCase(OfficeConfiguration.OfficeNameIndexName);
    private static readonly string roomNameIndex = SnakeCaseNamingConvention.ToSnakeCase(OfficeConfiguration.RoomNameIndexName);
    private static readonly string workEmailIndex = SnakeCaseNamingConvention.ToSnakeCase(EmployeeConfiguration.EmailIndexName);

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateException { InnerException: PostgresException violation, Entries: [var entry] }) return false;

        Error? error = entry.Entity switch
        {
            Office office when violation.ConstraintName == officeNameIndex => OfficeErrors.NameTaken(office.Name),
            Room room when violation.ConstraintName == roomNameIndex => OfficeErrors.RoomNameTaken(room.Name),
            Employee employee when violation.ConstraintName == workEmailIndex => EmployeeErrors.EmailTaken(employee.Email),
            _ => null,
        };
        if (error is null) return false;

        await error.ToHttpResult().ExecuteAsync(httpContext);

        return true;
    }
}
