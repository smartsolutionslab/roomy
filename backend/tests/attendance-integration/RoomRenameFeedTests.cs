using Microsoft.EntityFrameworkCore;
using Shouldly;
using SmartSolutionsLab.Roomy.Attendance.Application.Queries;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Messaging;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Rooms;
using SmartSolutionsLab.Roomy.Contracts.Organization;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using ReservationRow = SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Reservations.Reservation;

namespace SmartSolutionsLab.Roomy.Attendance.IntegrationTests;

public sealed class RoomRenameFeedTests(PostgresEventStoreFixture fixture) : IClassFixture<PostgresEventStoreFixture>
{
    private static readonly DateTimeOffset occurredAt = new(2026, 6, 9, 9, 0, 0, TimeSpan.Zero);

    private readonly Guid companyId = Guid.CreateVersion7();
    private readonly Guid officeId = Guid.CreateVersion7();
    private readonly Guid roomId = Guid.CreateVersion7();

    [Fact]
    public async Task A_renamed_room_shows_its_new_name_in_the_catalogue_occupancy_and_my_reservations()
    {
        var employeeId = Guid.CreateVersion7();
        var date = new DateOnly(2026, 6, 8);
        await ConsumeAsync(new OfficeOpened(officeId, companyId, "Munich", "DE", occurredAt));
        await ConsumeAsync(new RoomAdded(roomId, officeId, companyId, "Aurora", 8, occurredAt));
        await ReserveAsync(employeeId, date);

        await ConsumeAsync(Renamed("Renamed", 1));

        await using var query = fixture.CreateDbContext();
        var cancellationToken = TestContext.Current.CancellationToken;
        var bookable = await new BookableRoomsReadModel(query).GetAsync(CompanyIdentifier.From(companyId), cancellationToken);
        var occupancy = await new OccupancyReadModel(query).GetAsync(
            CompanyIdentifier.From(companyId),
            OccupancyScope.ForOffice(OfficeIdentifier.From(officeId)),
            BookingDateRange.Between(BookingDate.From(date), BookingDate.From(date)),
            cancellationToken);
        var reservations = await new MyReservationsReadModel(query).GetAsync(EmployeeIdentifier.From(employeeId), PageRequest.From(null, null), cancellationToken);

        var listed = bookable.ShouldHaveSingleItem();
        listed.RoomName.ShouldBe("Renamed");
        listed.Capacity.Value.ShouldBe(8);
        occupancy.Value.Rooms.ShouldHaveSingleItem().RoomName.ShouldBe("Renamed");
        reservations.Items.ShouldHaveSingleItem().RoomName.ShouldBe("Renamed");
    }

    [Fact]
    public async Task The_later_of_two_renames_stays_when_the_earlier_one_arrives_last()
    {
        await ConsumeAsync(new RoomAdded(roomId, officeId, companyId, "Aurora", 8, occurredAt));

        await ConsumeAsync(Renamed("Second", 2));
        await ConsumeAsync(Renamed("First", 1));

        (await StoredAsync()).Name.ShouldBe("Second");
    }

    [Fact]
    public async Task Two_renames_in_order_end_with_the_later_name()
    {
        await ConsumeAsync(new RoomAdded(roomId, officeId, companyId, "Aurora", 8, occurredAt));

        await ConsumeAsync(Renamed("First", 1));
        await ConsumeAsync(Renamed("Second", 2));

        (await StoredAsync()).Name.ShouldBe("Second");
    }

    [Fact]
    public async Task A_rename_that_arrives_before_room_added_is_kept()
    {
        await ConsumeAsync(Renamed("Renamed", 1));

        var early = await StoredAsync();
        early.Name.ShouldBe("Renamed");
        early.CompanyId.ShouldBe(companyId);
        early.OfficeId.ShouldBe(officeId);
        early.Capacity.ShouldBe(8);

        await ConsumeAsync(new RoomAdded(roomId, officeId, companyId, "Aurora", 8, occurredAt));

        (await StoredAsync()).Name.ShouldBe("Renamed");
    }

    [Fact]
    public async Task A_repeated_room_added_does_not_undo_a_rename()
    {
        await ConsumeAsync(new RoomAdded(roomId, officeId, companyId, "Aurora", 8, occurredAt));
        await ConsumeAsync(Renamed("Renamed", 1));

        await ConsumeAsync(new RoomAdded(roomId, officeId, companyId, "Aurora", 8, occurredAt));

        (await StoredAsync()).Name.ShouldBe("Renamed");
    }

    [Fact]
    public async Task A_repeated_rename_changes_nothing()
    {
        await ConsumeAsync(new RoomAdded(roomId, officeId, companyId, "Aurora", 8, occurredAt));
        await ConsumeAsync(Renamed("Renamed", 1));

        await ConsumeAsync(Renamed("Renamed", 1));

        var stored = await StoredAsync();
        stored.Name.ShouldBe("Renamed");
        stored.NameVersion.ShouldBe(1);
    }

    [Fact]
    public async Task An_older_rename_processed_at_the_same_moment_fails_and_loses_on_retry()
    {
        await ConsumeAsync(new RoomAdded(roomId, officeId, companyId, "Aurora", 8, occurredAt));
        await using var overtaken = fixture.CreateDbContext();
        await overtaken.Rooms.SingleAsync(room => room.RoomId == roomId, TestContext.Current.CancellationToken);
        await ConsumeAsync(Renamed("Second", 2));

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() =>
            new RoomRenamedConsumer(overtaken).Handle(Renamed("First", 1), TestContext.Current.CancellationToken));
        await ConsumeAsync(Renamed("First", 1));

        (await StoredAsync()).Name.ShouldBe("Second");
    }

    [Fact]
    public async Task The_first_rename_applies_to_a_row_stored_without_a_version()
    {
        await using (var context = fixture.CreateDbContext())
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO rooms (room_id, office_id, company_id, capacity, name) VALUES ({roomId}, {officeId}, {companyId}, {8}, {"Aurora"})",
                TestContext.Current.CancellationToken);
        }

        await ConsumeAsync(Renamed("Renamed", 1));

        (await StoredAsync()).Name.ShouldBe("Renamed");
    }

    private RoomRenamed Renamed(string name, int version) =>
        new(roomId, officeId, companyId, name, 8, version, occurredAt);

    private async Task<Room> StoredAsync()
    {
        await using var query = fixture.CreateDbContext();
        return await query.Rooms.SingleAsync(room => room.RoomId == roomId, TestContext.Current.CancellationToken);
    }

    private async Task ReserveAsync(Guid employeeId, DateOnly date)
    {
        await using var context = fixture.CreateDbContext();
        context.Reservations.Add(new ReservationRow
        {
            ReservationId = Guid.CreateVersion7(),
            CompanyId = companyId,
            EmployeeId = employeeId,
            OfficeId = officeId,
            RoomId = roomId,
            Date = date,
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task ConsumeAsync(OfficeOpened message)
    {
        await using var context = fixture.CreateDbContext();
        await new OfficeOpenedConsumer(context).Handle(message, TestContext.Current.CancellationToken);
    }

    private async Task ConsumeAsync(RoomAdded message)
    {
        await using var context = fixture.CreateDbContext();
        await new RoomAddedConsumer(context).Handle(message, TestContext.Current.CancellationToken);
    }

    private async Task ConsumeAsync(RoomRenamed message)
    {
        await using var context = fixture.CreateDbContext();
        await new RoomRenamedConsumer(context).Handle(message, TestContext.Current.CancellationToken);
    }
}
