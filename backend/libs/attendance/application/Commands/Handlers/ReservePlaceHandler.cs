using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Attendance.Application.Ports;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Attendance.Application.Commands.Handlers;

public sealed class ReservePlaceHandler(IAttendanceDayRepository attendanceDays, IRoomDirectory rooms, IBusinessClock clock)
    : ICommandHandler<ReservePlace, ReservedPlace>
{
    public async Task<Result<ReservedPlace>> HandleAsync(ReservePlace command, CancellationToken cancellationToken)
    {
        var (company, employee, actor, roomIdentifier, bookingDate, actorIsAdmin) = command;

        if (employee != actor && !actorIsAdmin)
        {
            return AttendanceDayErrors.NotAuthorizedToReserve();
        }

        var entry = await rooms.FindAsync(roomIdentifier, cancellationToken);
        if (entry.IsFailure) return entry.Error;

        var (room, capacity) = entry.Value;

        var occurredAt = clock.Now;
        var today = clock.Today;

        var reservation = await attendanceDays.MutateAsync(
            company,
            bookingDate,
            attendanceDay => attendanceDay.Reserve(employee, room, capacity, today, occurredAt),
            cancellationToken);
        if (reservation.IsFailure) return reservation.Error;

        return new ReservedPlace(reservation.Value, room.Office);
    }
}
