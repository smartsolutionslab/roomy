using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Domain;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices.Events;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Domain.Offices;

public sealed class OfficeDomainEventTests
{
    [Fact]
    public void Creating_an_office_raises_office_opened()
    {
        var company = CompanyIdentifier.New();

        var office = Office.Create(company, OfficeName.From("HQ"), Location.From("Berlin"));

        var opened = office.DomainEvents.OfType<OfficeOpened>().ShouldHaveSingleItem();
        opened.Office.ShouldBe(office.Identifier);
        opened.Company.ShouldBe(company);
        opened.Name.ShouldBe(office.Name);
        opened.Location.ShouldBe(office.Location);
    }

    [Fact]
    public void Adding_a_room_raises_room_added()
    {
        var office = Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));
        office.ClearDomainEvents();

        var result = office.AddRoom(RoomName.From("A1"), Capacity.From(8));

        result.IsSuccess.ShouldBeTrue();
        var added = office.DomainEvents.OfType<RoomAdded>().ShouldHaveSingleItem();
        added.Room.ShouldBe(result.Value.Identifier);
        added.Office.ShouldBe(office.Identifier);
        added.Company.ShouldBe(office.CompanyIdentifier);
        added.Name.ShouldBe(result.Value.Name);
        added.Capacity.ShouldBe(result.Value.Capacity);
    }

    [Fact]
    public void A_rejected_room_raises_no_event()
    {
        var office = Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));
        office.AddRoom(RoomName.From("A1"), Capacity.From(8));
        office.ClearDomainEvents();

        var duplicate = office.AddRoom(RoomName.From("A1"), Capacity.From(4));

        duplicate.IsFailure.ShouldBeTrue();
        office.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Renaming_an_office_raises_office_renamed_with_the_new_name()
    {
        var office = Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));
        office.ClearDomainEvents();

        office.Rename(OfficeName.From("Headquarters"));

        var renamed = office.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<OfficeRenamed>();
        renamed.Office.ShouldBe(office.Identifier);
        renamed.Company.ShouldBe(office.CompanyIdentifier);
        renamed.Name.ShouldBe(OfficeName.From("Headquarters"));
        renamed.NameVersion.ShouldBe(office.NameVersion);
    }

    [Fact]
    public void Each_office_rename_carries_the_next_version()
    {
        var office = Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));

        office.Rename(OfficeName.From("Headquarters"));
        office.Rename(OfficeName.From("HQ"));

        office.DomainEvents.OfType<OfficeRenamed>().Select(renamed => renamed.NameVersion.Value).ShouldBe([1, 2]);
    }

    [Fact]
    public void Renaming_an_office_to_its_current_name_raises_no_event()
    {
        var office = Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));
        office.ClearDomainEvents();

        office.Rename(OfficeName.From("HQ"));

        office.DomainEvents.ShouldBeEmpty();
        office.NameVersion.ShouldBe(NameVersion.Initial);
    }

    [Fact]
    public void Renaming_a_room_raises_room_renamed_with_the_new_name_and_its_capacity()
    {
        var office = Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));
        var room = office.AddRoom(RoomName.From("A1"), Capacity.From(8)).Value;
        office.ClearDomainEvents();

        office.RenameRoom(room.Identifier, RoomName.From("Polaris"));

        var renamed = office.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<RoomRenamed>();
        renamed.Room.ShouldBe(room.Identifier);
        renamed.Office.ShouldBe(office.Identifier);
        renamed.Company.ShouldBe(office.CompanyIdentifier);
        renamed.Name.ShouldBe(RoomName.From("Polaris"));
        renamed.Capacity.ShouldBe(Capacity.From(8));
        renamed.NameVersion.ShouldBe(room.NameVersion);
    }

    [Fact]
    public void Each_room_counts_its_own_renames()
    {
        var office = Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));
        var aurora = office.AddRoom(RoomName.From("Aurora"), Capacity.From(8)).Value;
        var borealis = office.AddRoom(RoomName.From("Borealis"), Capacity.From(4)).Value;

        office.RenameRoom(aurora.Identifier, RoomName.From("Polaris"));
        office.RenameRoom(aurora.Identifier, RoomName.From("Sirius"));
        office.RenameRoom(borealis.Identifier, RoomName.From("Vega"));

        aurora.NameVersion.ShouldBe(NameVersion.From(2));
        borealis.NameVersion.ShouldBe(NameVersion.From(1));
        office.NameVersion.ShouldBe(NameVersion.Initial);
    }

    [Fact]
    public void Renaming_a_room_to_its_current_name_succeeds_and_raises_no_event()
    {
        var office = Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));
        var room = office.AddRoom(RoomName.From("A1"), Capacity.From(8)).Value;
        var originalName = room.Name;
        office.ClearDomainEvents();

        var result = office.RenameRoom(room.Identifier, RoomName.From("A1"));

        result.IsSuccess.ShouldBeTrue();
        room.Name.ShouldBeSameAs(originalName);
        room.NameVersion.ShouldBe(NameVersion.Initial);
        office.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void A_rejected_room_rename_raises_no_event()
    {
        var office = Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));
        office.AddRoom(RoomName.From("A1"), Capacity.From(8));
        var second = office.AddRoom(RoomName.From("B1"), Capacity.From(4)).Value;
        office.ClearDomainEvents();

        var result = office.RenameRoom(second.Identifier, RoomName.From("A1"));

        result.IsFailure.ShouldBeTrue();
        second.NameVersion.ShouldBe(NameVersion.Initial);
        office.DomainEvents.ShouldBeEmpty();
    }
}
