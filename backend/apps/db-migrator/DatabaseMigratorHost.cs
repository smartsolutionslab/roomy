using SmartSolutionsLab.Roomy.Attendance.Infrastructure;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.Identity.Infrastructure;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence.EfCore;
using SmartSolutionsLab.Roomy.Organization.Infrastructure;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.ServiceDefaults;

namespace SmartSolutionsLab.Roomy.DbMigrator;

public static class DatabaseMigratorHost
{
    public static IHost Build(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        builder.AddServiceDefaults();

        var identityConnectionString = builder.Configuration.GetIdentityConnectionString();
        builder.Services.AddRoomyDbContext<IdentityDbContext>(identityConnectionString).AddMigrationTarget<IdentityDbContext>();

        var organizationConnectionString = builder.Configuration.GetOrganizationConnectionString();
        builder.Services.AddRoomyDbContext<OrganizationDbContext>(organizationConnectionString).AddMigrationTarget<OrganizationDbContext>();

        var attendanceConnectionString = builder.Configuration.GetAttendanceConnectionString();
        builder.Services.AddRoomyDbContext<AttendanceDbContext>(attendanceConnectionString).AddMigrationTarget<AttendanceDbContext>();

        builder.Services.AddSingleton<DatabaseMigrator>();

        return builder.Build();
    }
}
