using Microsoft.EntityFrameworkCore;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Integration;
using SmartSolutionsLab.Roomy.Infrastructure.Messaging;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

public sealed class OrganizationUnitOfWorkTests
{
    private static readonly DateTimeOffset occurredAt = new(2026, 6, 9, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Saving_drains_office_opened_and_room_added_to_the_outbox_then_clears_them()
    {
        await using var context = NewContext();
        var company = CompanyIdentifier.New();
        var office = Office.Create(company, OfficeName.From("HQ"), Location.From("Berlin"));
        var room = office.AddRoom(RoomName.From("A1"), Capacity.From(8)).Value;
        context.Add(office);
        var outbox = new CapturingOutbox();

        await new OrganizationUnitOfWork(context, outbox, new FixedTimeProvider(occurredAt)).SaveChangesAsync(TestContext.Current.CancellationToken);

        var opened = outbox.Published.OfType<SmartSolutionsLab.Roomy.Contracts.Organization.OfficeOpened>().ShouldHaveSingleItem();
        opened.OfficeId.ShouldBe(office.Identifier.Value);
        opened.CompanyId.ShouldBe(company.Value);
        opened.Name.ShouldBe("HQ");
        opened.Location.ShouldBe("Berlin");
        opened.OccurredAt.ShouldBe(occurredAt);

        var added = outbox.Published.OfType<SmartSolutionsLab.Roomy.Contracts.Organization.RoomAdded>().ShouldHaveSingleItem();
        added.RoomId.ShouldBe(room.Identifier.Value);
        added.OfficeId.ShouldBe(office.Identifier.Value);
        added.CompanyId.ShouldBe(company.Value);
        added.Capacity.ShouldBe(8);

        office.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task Saving_drains_office_renamed_and_room_renamed_to_the_outbox_then_clears_them()
    {
        await using var context = NewContext();
        var company = CompanyIdentifier.New();
        var office = Office.Create(company, OfficeName.From("HQ"), Location.From("Berlin"));
        var room = office.AddRoom(RoomName.From("A1"), Capacity.From(8)).Value;
        office.ClearDomainEvents();
        office.Rename(OfficeName.From("Headquarters"));
        office.RenameRoom(room.Identifier, RoomName.From("Polaris"));
        context.Add(office);
        var outbox = new CapturingOutbox();

        await new OrganizationUnitOfWork(context, outbox, new FixedTimeProvider(occurredAt)).SaveChangesAsync(TestContext.Current.CancellationToken);

        outbox.Published.ShouldBe(
        [
            new Contracts.Organization.OfficeRenamed(office.Identifier.Value, company.Value, "Headquarters", 1, occurredAt),
            new Contracts.Organization.RoomRenamed(room.Identifier.Value, office.Identifier.Value, company.Value, "Polaris", 8, 1, occurredAt),
        ]);
        office.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task Saving_drains_employee_hired_to_the_outbox_with_the_user_and_encrypted_credential()
    {
        await using var context = NewContext();
        var user = UserIdentifier.New();
        var employee = Employee.Hire(
            CompanyIdentifier.New(), user, EmployeeName.From("Ada"), WorkEmail.From("ada@example.com"),
            EmployeeRole.Administrator, EncryptedCredential.From("encrypted-credential"));
        context.Add(employee);
        var outbox = new CapturingOutbox();

        await new OrganizationUnitOfWork(context, outbox, new FixedTimeProvider(occurredAt)).SaveChangesAsync(TestContext.Current.CancellationToken);

        var hired = outbox.Published.OfType<SmartSolutionsLab.Roomy.Contracts.Organization.EmployeeHired>().ShouldHaveSingleItem();
        hired.EmployeeId.ShouldBe(employee.Identifier.Value);
        hired.UserId.ShouldBe(user.Value);
        hired.Email.ShouldBe("ada@example.com");
        hired.DisplayName.ShouldBe("Ada");
        hired.Role.ShouldBe(Contracts.Organization.HiredRole.Administrator);
        hired.EncryptedInitialPassword.ShouldBe("encrypted-credential");
        hired.OccurredAt.ShouldBe(occurredAt);
        employee.DomainEvents.ShouldBeEmpty();
    }

    private static OrganizationDbContext NewContext() =>
        new(new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseNpgsql("Host=unused;Database=unused;Username=unused;Password=unused")
            .Options);

    private sealed class CapturingOutbox : IIntegrationEventOutbox
    {
        public List<IIntegrationEvent> Published { get; } = [];

        public Task SaveAndPublishAsync(DbContext context, IReadOnlyCollection<IIntegrationEvent> integrationEvents, CancellationToken cancellationToken)
        {
            Published.AddRange(integrationEvents);
            return Task.CompletedTask;
        }
    }
}
