using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Roomy.Attendance.Application.Ports;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Employees;

public sealed class EmployeeDirectory(AttendanceDbContext context) : IEmployeeDirectory
{
    public async Task<Result<EmployeeIdentifier>> FindByUserAsync(UserIdentifier user, CancellationToken cancellationToken)
    {
        var link = await context.Employees
            .Where(employee => employee.UserId == user.Value)
            .Select(employee => new { employee.EmployeeId })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return link is null
            ? AttendanceReadModelErrors.UnknownEmployee()
            : EmployeeIdentifier.From(link.EmployeeId);
    }
}
