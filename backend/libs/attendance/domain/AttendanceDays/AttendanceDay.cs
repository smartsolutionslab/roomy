using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays.Events;
using SmartSolutionsLab.Roomy.SharedKernel;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;

public sealed class AttendanceDay : EventSourcedAggregate
{
    private readonly List<Reservation> reservations = [];

    private AttendanceDay(CompanyIdentifier company, BookingDate date)
    {
        Company = company;
        Date = date;
    }

    public CompanyIdentifier Company { get; }

    public BookingDate Date { get; }

    public IReadOnlyCollection<Reservation> Reservations => reservations;

    public static AttendanceDay For(CompanyIdentifier company, BookingDate date) => new(company, date);

    public Result<ReservationIdentifier> Reserve(
        EmployeeIdentifier employee,
        RoomReference room,
        RoomCapacity capacity,
        BookingDate today,
        DateTimeOffset occurredAt)
    {
        if (!BookingWindow.IsBookable(Date, today))
        {
            return AttendanceDayErrors.NotBookable();
        }

        if (reservations.Exists(reservation => reservation.Employee == employee))
        {
            return AttendanceDayErrors.AlreadyReservedToday();
        }

        var placesTaken = reservations.Count(reservation => reservation.Room == room.Room);
        if (placesTaken >= capacity.Value)
        {
            return AttendanceDayErrors.RoomFull();
        }

        var reservationId = ReservationIdentifier.New();
        Raise(new ReservationPlaced(
            reservationId.Value,
            Company.Value,
            Date.Value,
            employee.Value,
            room.Office.Value,
            room.Room.Value,
            occurredAt));

        return reservationId;
    }

    public Result Cancel(
        ReservationIdentifier reservation,
        BookingDate today,
        DateTimeOffset occurredAt)
    {
        var existing = reservations.Find(held => held.Identifier == reservation);
        if (existing is null) return AttendanceDayErrors.ReservationNotFound();

        if (Date.Value < today.Value) return AttendanceDayErrors.PastImmutable();

        Raise(new ReservationCancelled(
            existing.Identifier.Value,
            Company.Value,
            Date.Value,
            existing.Employee.Value,
            existing.Room.Value,
            occurredAt));

        return Result.Success();
    }

    protected override void Apply(object @event)
    {
        switch (@event)
        {
            case ReservationPlaced placed:
                reservations.Add(new Reservation(
                    ReservationIdentifier.From(placed.ReservationId),
                    EmployeeIdentifier.From(placed.EmployeeId),
                    OfficeIdentifier.From(placed.OfficeId),
                    RoomIdentifier.From(placed.RoomId)));
                break;

            case ReservationCancelled cancelled:
                reservations.RemoveAll(held => held.Identifier == ReservationIdentifier.From(cancelled.ReservationId));
                break;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(@event),
                    @event,
                    $"Unknown event type '{@event.GetType().Name}' cannot be applied to an AttendanceDay.");
        }
    }
}
