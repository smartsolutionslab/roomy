using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Application.Commands.Handlers;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices.Events;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Features;

public sealed class AddRoomToOfficeTests
{
    [Fact]
    public async Task Adding_a_room_returns_its_identifier_announces_it_and_commits()
    {
        var office = NewOffice();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new AddRoomToOfficeHandler(Holding(office), unitOfWork);

        var result = await handler.HandleAsync(
            new AddRoomToOffice(office.Identifier, RoomName.From("Aurora"), Capacity.From(8)),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        var room = office.Rooms.ShouldHaveSingleItem();
        room.Identifier.ShouldBe(result.Value);
        room.Name.ShouldBe(RoomName.From("Aurora"));
        room.Capacity.ShouldBe(Capacity.From(8));
        office.DomainEvents.OfType<RoomAdded>().ShouldHaveSingleItem().Room.ShouldBe(result.Value);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_room_name_already_used_in_the_office_is_rejected_and_nothing_is_committed()
    {
        var office = NewOffice();
        office.AddRoom(RoomName.From("Aurora"), Capacity.From(8));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new AddRoomToOfficeHandler(Holding(office), unitOfWork);

        var result = await handler.HandleAsync(
            new AddRoomToOffice(office.Identifier, RoomName.From("Aurora"), Capacity.From(4)),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("office.room_name_taken");
        office.Capacity.ShouldBe(8);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Adding_a_room_to_an_unknown_office_is_not_found_and_nothing_is_committed()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new AddRoomToOfficeHandler(HoldingNoOffice(), unitOfWork);

        var result = await handler.HandleAsync(
            new AddRoomToOffice(OfficeIdentifier.New(), RoomName.From("Aurora"), Capacity.From(8)),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("office.not_found");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static Office NewOffice() =>
        Office.Create(CompanyIdentifier.New(), OfficeName.From("HQ"), Location.From("Berlin"));

    private static IOfficeRepository Holding(Office office)
    {
        var offices = Substitute.For<IOfficeRepository>();
        offices.GetByIdentifierAsync(office.Identifier, Arg.Any<CancellationToken>()).Returns(Result.Success(office));
        return offices;
    }

    private static IOfficeRepository HoldingNoOffice()
    {
        var offices = Substitute.For<IOfficeRepository>();
        offices.GetByIdentifierAsync(Arg.Any<OfficeIdentifier>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<Office>(Error.NotFound("office.not_found", "No office has that identifier.")));
        return offices;
    }
}
