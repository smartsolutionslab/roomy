using Microsoft.EntityFrameworkCore;
using Shouldly;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Persistence;

namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.Tests;

public sealed class AttendanceModelTests
{
    [Fact]
    public void The_model_matches_the_migrations()
    {
        var options = new DbContextOptionsBuilder<AttendanceDbContext>().UseNpgsql("Host=localhost").Options;
        using var context = new AttendanceDbContext(options);

        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }
}
