using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Application.Commands.Handlers;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Features;

public sealed class RenameRoomTests
{
    [Fact]
    public async Task Renaming_a_room_updates_only_that_room_and_commits()
    {
        var office = NewOffice();
        var aurora = office.AddRoom(RoomName.From("Aurora"), Capacity.From(8)).Value;
        var borealis = office.AddRoom(RoomName.From("Borealis"), Capacity.From(4)).Value;
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RenameRoomHandler(Holding(office), unitOfWork);

        var result = await handler.HandleAsync(
            new RenameRoom(office.Identifier, aurora.Identifier, RoomName.From("Polaris")),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        aurora.Name.ShouldBe(RoomName.From("Polaris"));
        borealis.Name.ShouldBe(RoomName.From("Borealis"));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_name_used_by_another_room_of_the_office_is_rejected_and_nothing_is_committed()
    {
        var office = NewOffice();
        var aurora = office.AddRoom(RoomName.From("Aurora"), Capacity.From(8)).Value;
        office.AddRoom(RoomName.From("Borealis"), Capacity.From(4));
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RenameRoomHandler(Holding(office), unitOfWork);

        var result = await handler.HandleAsync(
            new RenameRoom(office.Identifier, aurora.Identifier, RoomName.From("Borealis")),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("office.room_name_taken");
        aurora.Name.ShouldBe(RoomName.From("Aurora"));
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Renaming_an_unknown_room_is_not_found_and_nothing_is_committed()
    {
        var office = NewOffice();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RenameRoomHandler(Holding(office), unitOfWork);

        var result = await handler.HandleAsync(
            new RenameRoom(office.Identifier, RoomIdentifier.New(), RoomName.From("Polaris")),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("office.room_not_found");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Renaming_a_room_of_an_unknown_office_is_not_found_and_nothing_is_committed()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var handler = new RenameRoomHandler(HoldingNoOffice(), unitOfWork);

        var result = await handler.HandleAsync(
            new RenameRoom(OfficeIdentifier.New(), RoomIdentifier.New(), RoomName.From("Polaris")),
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
