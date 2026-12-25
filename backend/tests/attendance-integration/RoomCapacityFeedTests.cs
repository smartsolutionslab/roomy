using Shouldly;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Messaging;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Rooms;
using SmartSolutionsLab.Roomy.Contracts.Organization;

namespace SmartSolutionsLab.Roomy.Attendance.IntegrationTests;

public sealed class RoomCapacityFeedTests(PostgresEventStoreFixture fixture) : IClassFixture<PostgresEventStoreFixture>
{
    private static readonly DateTimeOffset occurredAt = new(2026, 6, 9, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_room_added_event_is_mirrored_with_its_capacity_and_owning_office()
    {
        var roomId = Guid.CreateVersion7();
        var office = Guid.CreateVersion7();
        await ConsumeAsync(new RoomAdded(roomId, office, Guid.CreateVersion7(), "A1", 8, occurredAt));

        await using var query = fixture.CreateDbContext();
        var entry = await new RoomDirectory(query).FindAsync(
            RoomIdentifier.From(roomId),
            TestContext.Current.CancellationToken);

        entry.IsSuccess.ShouldBeTrue();
        entry.Value.Capacity.ShouldBe(RoomCapacity.From(8));
        entry.Value.Room.ShouldBe(RoomReference.From(OfficeIdentifier.From(office), RoomIdentifier.From(roomId)));
    }

    [Fact]
    public async Task An_unknown_room_is_not_found()
    {
        await using var query = fixture.CreateDbContext();

        var result = await new RoomDirectory(query)
            .FindAsync(RoomIdentifier.New(), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("unknown_room");
    }

    [Fact]
    public async Task A_repeated_room_added_updates_the_capacity_in_place()
    {
        var roomId = Guid.CreateVersion7();
        var office = Guid.CreateVersion7();
        var company = Guid.CreateVersion7();
        await ConsumeAsync(new RoomAdded(roomId, office, company, "A1", 8, occurredAt));
        await ConsumeAsync(new RoomAdded(roomId, office, company, "A1", 5, occurredAt));

        await using var query = fixture.CreateDbContext();
        var entry = await new RoomDirectory(query).FindAsync(
            RoomIdentifier.From(roomId),
            TestContext.Current.CancellationToken);

        entry.Value.Capacity.ShouldBe(RoomCapacity.From(5));
    }

    private async Task ConsumeAsync(RoomAdded message)
    {
        await using var context = fixture.CreateDbContext();
        await new RoomAddedConsumer(context).Handle(message, TestContext.Current.CancellationToken);
    }
}
