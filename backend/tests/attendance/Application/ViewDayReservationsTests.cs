using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Attendance.Application.Queries;
using SmartSolutionsLab.Roomy.Attendance.Application.Queries.Handlers;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Attendance.Tests.Application;

public class ViewDayReservationsTests
{
    private static readonly BookingDate bookingDate = BookingDate.From(BookingDates.FirstMondayOnOrAfter(new DateOnly(2026, 6, 1)));
    private static readonly DateTimeOffset occurredAt = new(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly CompanyIdentifier company = CompanyIdentifier.New();

    [Fact]
    public async Task It_returns_every_reservation_of_the_requested_company_day()
    {
        var day = AttendanceDay.For(company, bookingDate);
        var first = Reserve(day);
        var second = Reserve(day);
        var handler = new ViewDayReservationsHandler(RepositoryHolding(day));

        var result = await handler.HandleAsync(
            new ViewDayReservations(company, bookingDate), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe([first, second]);
    }

    [Fact]
    public async Task A_cancelled_reservation_is_not_returned()
    {
        var day = AttendanceDay.For(company, bookingDate);
        var cancelled = Reserve(day);
        var kept = Reserve(day);
        day.Cancel(cancelled.Reservation, bookingDate, occurredAt).IsSuccess.ShouldBeTrue();
        var handler = new ViewDayReservationsHandler(RepositoryHolding(day));

        var result = await handler.HandleAsync(
            new ViewDayReservations(company, bookingDate), TestContext.Current.CancellationToken);

        result.Value.ShouldBe([kept]);
    }

    [Fact]
    public async Task A_day_without_reservations_returns_an_empty_list()
    {
        var handler = new ViewDayReservationsHandler(RepositoryHolding(AttendanceDay.For(company, bookingDate)));

        var result = await handler.HandleAsync(
            new ViewDayReservations(company, bookingDate), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeEmpty();
    }

    private static ReservationView Reserve(AttendanceDay day)
    {
        var employee = EmployeeIdentifier.New();
        var room = RoomReference.From(OfficeIdentifier.New(), RoomIdentifier.New());
        var reservation = day.Reserve(employee, room, RoomCapacity.From(8), bookingDate, occurredAt);
        return new ReservationView(reservation.Value, room.Office, room.Room, bookingDate, employee);
    }

    private static IAttendanceDayRepository RepositoryHolding(AttendanceDay day)
    {
        var repository = Substitute.For<IAttendanceDayRepository>();
        repository.LoadAsync(day.Company, day.Date, Arg.Any<CancellationToken>()).Returns(day);
        return repository;
    }
}
