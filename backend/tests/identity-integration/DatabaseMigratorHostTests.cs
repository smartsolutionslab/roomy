using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.DbMigrator;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;

namespace SmartSolutionsLab.Roomy.Identity.IntegrationTests;

public sealed class DatabaseMigratorHostTests
{
    [Fact]
    public void Builds_in_development_with_service_validation_on()
    {
        using var host = BuildDevelopmentHost();

        Should.Throw<InvalidOperationException>(() => host.Services.GetRequiredService<IdentityDbContext>())
            .Message.ShouldContain("from root provider");
    }

    [Fact]
    public void Resolves_every_migration_target_with_its_own_migrations()
    {
        using var host = BuildDevelopmentHost();
        using var scope = host.Services.CreateScope();

        var targets = host.Services.GetServices<MigrationTarget>().Select(target => target.ContextType).ToList();

        targets.ShouldBe([typeof(IdentityDbContext), typeof(OrganizationDbContext), typeof(AttendanceDbContext)]);
        foreach (var target in targets)
        {
            var context = (DbContext)scope.ServiceProvider.GetRequiredService(target);
            context.Database.GetMigrations().ShouldNotBeEmpty();
        }
    }

    private static IHost BuildDevelopmentHost() =>
        DatabaseMigratorHost.Build(
        [
            "--environment=Development",
            "--ConnectionStrings:identity=Host=localhost;Database=identity",
            "--ConnectionStrings:organization=Host=localhost;Database=organization",
            "--ConnectionStrings:attendance=Host=localhost;Database=attendance",
        ]);
}
