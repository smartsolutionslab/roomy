using Microsoft.Extensions.Configuration;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence;

namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure;

public static class AttendanceConnectionStringExtensions
{
    public static string GetAttendanceConnectionString(this IConfiguration configuration) =>
        configuration.GetRequiredConnectionString("attendance");
}
