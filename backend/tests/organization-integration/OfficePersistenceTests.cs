using Microsoft.EntityFrameworkCore;
using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Domain;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

public sealed class OfficePersistenceTests(PostgresDatabaseFixture fixture)
    : IClassFixture<PostgresDatabaseFixture>
{
    private static readonly CompanyIdentifier company = CompanyIdentifier.New();

    private static async Task<Office> LoadAsync(OrganizationDbContext context, OfficeIdentifier identifier) =>
        (await new OfficeRepository(context).GetByIdentifierAsync(identifier, TestContext.Current.CancellationToken)).Value;

    private async Task RenameAsync(OfficeIdentifier identifier, Action<Office> rename)
    {
        await using var context = fixture.CreateContext();
        rename(await LoadAsync(context, identifier));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task PersistAsync(Office office)
    {
        await using var context = fixture.CreateContext();
        await new OfficeRepository(context).AddAsync(office, TestContext.Current.CancellationToken);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Round_trips_an_office_with_its_rooms_and_derived_capacity()
    {
        var office = Office.Create(company, OfficeName.From("HQ Berlin"), Location.From("Berlin"));
        office.AddRoom(RoomName.From("Aurora"), Capacity.From(8));
        office.AddRoom(RoomName.From("Borealis"), Capacity.From(4));
        await PersistAsync(office);

        await using var context = fixture.CreateContext();
        var found = await new OfficeRepository(context).GetByIdentifierAsync(office.Identifier, TestContext.Current.CancellationToken);

        found.IsSuccess.ShouldBeTrue();
        found.Value.Name.ShouldBe(OfficeName.From("HQ Berlin"));
        found.Value.Location.ShouldBe(Location.From("Berlin"));
        found.Value.Rooms.Count.ShouldBe(2);
        found.Value.Capacity.ShouldBe(12);
    }

    [Fact]
    public async Task Renames_are_stored_with_their_version()
    {
        var office = Office.Create(company, OfficeName.From("Renamed Office"), Location.From("Berlin"));
        var room = office.AddRoom(RoomName.From("Aurora"), Capacity.From(8)).Value;
        await PersistAsync(office);

        await RenameAsync(office.Identifier, stored =>
        {
            stored.Rename(OfficeName.From("Twice Renamed Office"));
            stored.RenameRoom(room.Identifier, RoomName.From("Polaris"));
        });
        await RenameAsync(office.Identifier, stored => stored.Rename(OfficeName.From("Renamed Office")));

        await using var context = fixture.CreateContext();
        var found = await LoadAsync(context, office.Identifier);
        found.Name.ShouldBe(OfficeName.From("Renamed Office"));
        found.NameVersion.ShouldBe(NameVersion.From(2));
        found.Rooms.ShouldHaveSingleItem().NameVersion.ShouldBe(NameVersion.From(1));
    }

    [Fact]
    public async Task The_later_of_two_overlapping_office_renames_is_rejected()
    {
        var office = Office.Create(company, OfficeName.From("Contested Office"), Location.From("Berlin"));
        await PersistAsync(office);
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();
        (await LoadAsync(first, office.Identifier)).Rename(OfficeName.From("First Office Name"));
        (await LoadAsync(second, office.Identifier)).Rename(OfficeName.From("Second Office Name"));

        await first.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(TestContext.Current.CancellationToken));

        await using var context = fixture.CreateContext();
        var stored = await LoadAsync(context, office.Identifier);
        stored.Name.ShouldBe(OfficeName.From("First Office Name"));
        stored.NameVersion.ShouldBe(NameVersion.From(1));
    }

    [Fact]
    public async Task The_later_of_two_overlapping_room_renames_is_rejected()
    {
        var office = Office.Create(company, OfficeName.From("Contested Room Office"), Location.From("Berlin"));
        var room = office.AddRoom(RoomName.From("Aurora"), Capacity.From(8)).Value;
        await PersistAsync(office);
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();
        (await LoadAsync(first, office.Identifier)).RenameRoom(room.Identifier, RoomName.From("Polaris"));
        (await LoadAsync(second, office.Identifier)).RenameRoom(room.Identifier, RoomName.From("Sirius"));

        await first.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(TestContext.Current.CancellationToken));

        await using var context = fixture.CreateContext();
        (await LoadAsync(context, office.Identifier)).Rooms.ShouldHaveSingleItem().Name.ShouldBe(RoomName.From("Polaris"));
    }

    [Fact]
    public async Task Overlapping_renames_of_different_rooms_both_succeed()
    {
        var office = Office.Create(company, OfficeName.From("Shared Office"), Location.From("Berlin"));
        var aurora = office.AddRoom(RoomName.From("Aurora"), Capacity.From(8)).Value;
        var borealis = office.AddRoom(RoomName.From("Borealis"), Capacity.From(4)).Value;
        await PersistAsync(office);
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();
        (await LoadAsync(first, office.Identifier)).RenameRoom(aurora.Identifier, RoomName.From("Polaris"));
        (await LoadAsync(second, office.Identifier)).RenameRoom(borealis.Identifier, RoomName.From("Sirius"));

        await first.SaveChangesAsync(TestContext.Current.CancellationToken);
        await second.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var context = fixture.CreateContext();
        (await LoadAsync(context, office.Identifier)).Rooms.Select(room => room.Name.Value)
            .ShouldBe(["Polaris", "Sirius"], ignoreOrder: true);
    }

    [Fact]
    public async Task ExistsByName_reflects_whether_the_office_name_is_taken_in_the_company()
    {
        await PersistAsync(Office.Create(company, OfficeName.From("Taken Office"), Location.From("Munich")));

        await using var context = fixture.CreateContext();
        var offices = new OfficeRepository(context);

        (await offices.ExistsByNameAsync(company, OfficeName.From("Taken Office"), TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await offices.ExistsByNameAsync(company, OfficeName.From("Absent Office"), TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task GetByIdentifier_returns_NotFound_for_an_unknown_office()
    {
        await using var context = fixture.CreateContext();
        var found = await new OfficeRepository(context).GetByIdentifierAsync(OfficeIdentifier.New(), TestContext.Current.CancellationToken);

        found.IsFailure.ShouldBeTrue();
        found.Error.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task Rejects_two_offices_with_the_same_name_in_the_company()
    {
        await PersistAsync(Office.Create(company, OfficeName.From("Duplicate"), Location.From("Berlin")));

        await Should.ThrowAsync<DbUpdateException>(() => PersistAsync(Office.Create(company, OfficeName.From("Duplicate"), Location.From("Munich"))));
    }
}
