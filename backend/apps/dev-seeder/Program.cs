using SmartSolutionsLab.Roomy.DevSeeder;

using var host = DevSeederHost.Build(args);
using var scope = host.Services.CreateScope();
var seeder = scope.ServiceProvider.GetRequiredService<Seeder>();
var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

try
{
    await seeder.SeedAsync(CancellationToken.None);
    return 0;
}
catch (Exception exception)
{
    logger.LogError(exception, "Dev seeding failed.");
    return 1;
}
