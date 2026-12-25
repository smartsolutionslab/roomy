using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Attendance.Application.Commands;
using SmartSolutionsLab.Roomy.Attendance.Application.Commands.Handlers;
using SmartSolutionsLab.Roomy.Attendance.Application.Ports;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.SharedKernel.Results;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Attendance.Tests.Application;

public class ReservePlaceHandlerTests
{
    private static readonly DateOnly mondayDate = BookingDates.FirstMondayOnOrAfter(new DateOnly(2026, 6, 1));
    private static readonly DateTimeOffset now = new(mondayDate.Year, mondayDate.Month, mondayDate.Day, 8, 0, 0, TimeSpan.Zero);
    private static readonly BookingDate bookingDate = BookingDate.From(mondayDate);
    private static readonly CompanyIdentifier company = CompanyIdentifier.New();
    private static readonly OfficeIdentifier owningOffice = OfficeIdentifier.New();

    [Fact]
    public async Task Reserving_an_available_room_applies_the_reservation_and_returns_its_id()
    {
        var repository = RepositoryThatApplies();
        var handler = new ReservePlaceHandler(repository, RoomDirectoryWith(capacity: 8), ClockAt(now, bookingDate));

        var result = await handler.HandleAsync(NewCommand(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Reservation.Value.ShouldNotBe(Guid.Empty);
        await repository.Received(1).MutateAsync(
            Arg.Any<CompanyIdentifier>(), Arg.Any<BookingDate>(),
            Arg.Any<Func<AttendanceDay, Result<ReservationIdentifier>>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_reservation_is_booked_in_the_office_the_directory_names_for_the_room()
    {
        var day = AttendanceDay.For(company, bookingDate);
        var command = NewCommand();
        var handler = new ReservePlaceHandler(RepositoryThatAppliesTo(day), RoomDirectoryWith(capacity: 8), ClockAt(now, bookingDate));

        var result = await handler.HandleAsync(command, TestContext.Current.CancellationToken);

        result.Value.Office.ShouldBe(owningOffice);
        var reservation = day.Reservations.ShouldHaveSingleItem();
        reservation.Identifier.ShouldBe(result.Value.Reservation);
        reservation.Office.ShouldBe(owningOffice);
        reservation.Room.ShouldBe(command.Room);
    }

    [Fact]
    public async Task A_room_at_the_capacity_the_directory_names_is_full()
    {
        var day = AttendanceDay.For(company, bookingDate);
        var handler = new ReservePlaceHandler(RepositoryThatAppliesTo(day), RoomDirectoryWith(capacity: 1), ClockAt(now, bookingDate));
        var first = NewCommand();
        var second = NewCommand() with { Room = first.Room };
        await handler.HandleAsync(first, TestContext.Current.CancellationToken);

        var result = await handler.HandleAsync(second, TestContext.Current.CancellationToken);

        result.Error.Code.ShouldBe("room_full");
    }

    [Fact]
    public async Task An_unknown_room_is_rejected_without_mutating_the_aggregate()
    {
        var repository = Substitute.For<IAttendanceDayRepository>();
        var handler = new ReservePlaceHandler(repository, RoomDirectoryWith(capacity: null), ClockAt(now, bookingDate));

        var result = await handler.HandleAsync(NewCommand(), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("unknown_room");
        await repository.DidNotReceive().MutateAsync(
            Arg.Any<CompanyIdentifier>(), Arg.Any<BookingDate>(),
            Arg.Any<Func<AttendanceDay, Result<ReservationIdentifier>>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_non_administrator_reserving_for_another_employee_is_forbidden_without_mutating()
    {
        var repository = Substitute.For<IAttendanceDayRepository>();
        var handler = new ReservePlaceHandler(repository, RoomDirectoryWith(capacity: 8), ClockAt(now, bookingDate));
        var onBehalf = NewCommand() with { Employee = EmployeeIdentifier.New(), ActorIsAdmin = false };

        var result = await handler.HandleAsync(onBehalf, TestContext.Current.CancellationToken);

        result.Error.Code.ShouldBe("not_authorized");
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
        await repository.DidNotReceive().MutateAsync(
            Arg.Any<CompanyIdentifier>(), Arg.Any<BookingDate>(),
            Arg.Any<Func<AttendanceDay, Result<ReservationIdentifier>>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_administrator_may_reserve_for_another_employee()
    {
        var repository = RepositoryThatApplies();
        var handler = new ReservePlaceHandler(repository, RoomDirectoryWith(capacity: 8), ClockAt(now, bookingDate));
        var onBehalf = NewCommand() with { Employee = EmployeeIdentifier.New(), ActorIsAdmin = true };

        var result = await handler.HandleAsync(onBehalf, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        await repository.Received(1).MutateAsync(
            Arg.Any<CompanyIdentifier>(), Arg.Any<BookingDate>(),
            Arg.Any<Func<AttendanceDay, Result<ReservationIdentifier>>>(), Arg.Any<CancellationToken>());
    }

    private static ReservePlace NewCommand()
    {
        var employee = EmployeeIdentifier.New();
        return new(company, employee, employee, RoomIdentifier.New(), bookingDate, ActorIsAdmin: false);
    }

    private static IAttendanceDayRepository RepositoryThatApplies() =>
        RepositoryThatAppliesTo(AttendanceDay.For(company, bookingDate));

    private static IAttendanceDayRepository RepositoryThatAppliesTo(AttendanceDay day)
    {
        var repository = Substitute.For<IAttendanceDayRepository>();
        repository.MutateAsync(
            Arg.Any<CompanyIdentifier>(), Arg.Any<BookingDate>(),
            Arg.Any<Func<AttendanceDay, Result<ReservationIdentifier>>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(
                call.Arg<Func<AttendanceDay, Result<ReservationIdentifier>>>()(day)));
        return repository;
    }

    private static IBusinessClock ClockAt(DateTimeOffset instant, BookingDate today)
    {
        var clock = Substitute.For<IBusinessClock>();
        clock.Now.Returns(instant);
        clock.Today.Returns(today);
        return clock;
    }

    private static IRoomDirectory RoomDirectoryWith(int? capacity)
    {
        var rooms = Substitute.For<IRoomDirectory>();
        rooms.FindAsync(Arg.Any<RoomIdentifier>(), Arg.Any<CancellationToken>())
            .Returns(call => capacity is null
                ? Result.Failure<RoomDirectoryEntry>(Error.NotFound("unknown_room", "The room is not known."))
                : Result.Success(new RoomDirectoryEntry(
                    RoomReference.From(owningOffice, call.Arg<RoomIdentifier>()),
                    RoomCapacity.From(capacity.Value))));
        return rooms;
    }
}
