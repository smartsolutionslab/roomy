using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Api.Seeding;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

public sealed class CompanySeederTests(PostgresDatabaseFixture fixture) : IClassFixture<PostgresDatabaseFixture>
{
    [Fact]
    public async Task The_company_gets_the_configured_identifier_and_keeps_it()
    {
        var configured = Guid.CreateVersion7();

        (await SeedAsync(configured)).ShouldBeEmpty();
        (await SeedAsync(configured)).ShouldBeEmpty();
        var warning = (await SeedAsync(Guid.CreateVersion7())).ShouldHaveSingleItem();

        warning.ShouldStartWith("Warning");
        warning.ShouldContain(configured.ToString());
        await using var context = fixture.CreateContext();
        var company = (await context.Companies.ToListAsync(TestContext.Current.CancellationToken)).ShouldHaveSingleItem();
        company.Identifier.Value.ShouldBe(configured);
    }

    private async Task<IReadOnlyList<string>> SeedAsync(Guid identifier)
    {
        await using var context = fixture.CreateContext();
        var logger = new RecordingLogger();
        var seeder = new CompanySeeder(
            new CompanyRepository(context), context, new CompanyOptions { Id = identifier, Name = "Roomy" }, logger);

        await seeder.SeedAsync(TestContext.Current.CancellationToken);

        return logger.Entries;
    }

    private sealed class RecordingLogger : ILogger<CompanySeeder>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add($"{logLevel}: {formatter(state, exception)}");
    }
}
