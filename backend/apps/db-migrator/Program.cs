using SmartSolutionsLab.Roomy.DbMigrator;

using var host = DatabaseMigratorHost.Build(args);

var migrator = host.Services.GetRequiredService<DatabaseMigrator>();
var logger = host.Services.GetRequiredService<ILogger<DatabaseMigrator>>();

try
{
    await migrator.MigrateAsync(CancellationToken.None);
    return 0;
}
catch (Exception exception)
{
    logger.LogError(exception, "Database migration failed; the schema was not fully applied.");
    return 1;
}
