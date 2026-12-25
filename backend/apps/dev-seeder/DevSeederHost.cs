using SmartSolutionsLab.Roomy.Attendance.Infrastructure;
using SmartSolutionsLab.Roomy.Identity.Infrastructure;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.Infrastructure.Cryptography;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence.EfCore;
using SmartSolutionsLab.Roomy.Organization.Infrastructure;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;

namespace SmartSolutionsLab.Roomy.DevSeeder;

internal static class DevSeederHost
{
    public static IHost Build(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        builder.AddServiceDefaults();

        var identityConnectionString = builder.Configuration.GetIdentityConnectionString();
        builder.Services.AddRoomyDbContext<IdentityDbContext>(identityConnectionString);

        var organizationConnectionString = builder.Configuration.GetOrganizationConnectionString();
        builder.Services.AddRoomyDbContext<OrganizationDbContext>(organizationConnectionString);

        var attendanceConnectionString = builder.Configuration.GetAttendanceConnectionString();
        builder.Services.AddAttendancePersistence(attendanceConnectionString);

        var (keycloakBaseAddress, keycloakAdmin) = builder.Configuration.ReadKeycloakAdmin();
        builder.Services.AddKeycloakIdentityProvider(keycloakBaseAddress, keycloakAdmin);
        builder.Services.AddCredentialEncryption(builder.Configuration);

        var seed = builder.Configuration.GetSection("Seed");
        var companyId = Guid.Parse(seed["CompanyId"] ?? throw new InvalidOperationException("Missing configuration 'Seed:CompanyId'."));
        builder.Services.AddSingleton(new SeedOptions(companyId, seed["EmployeePassword"] ?? "ObexLabs.2025"));
        builder.Services.AddScoped<Seeder>();

        return builder.Build();
    }
}
