using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Roomy.Attendance.Application.Ports;
using SmartSolutionsLab.Roomy.Attendance.Application.Queries;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;

namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels;

public sealed class MyReservationsReadModel(AttendanceDbContext context) : IMyReservationsReadModel
{
    public async Task<Page<MyReservationView>> GetAsync(EmployeeIdentifier employee, PageRequest request, CancellationToken cancellationToken)
    {
        var cursor = request.DecodeCursor<ReservationCursor>();

        var employeeId = employee.Value;
        var reservations = context.Reservations.AsNoTracking().Where(reservation => reservation.EmployeeId == employeeId);
        if (cursor is { } last)
        {
            var lastDate = last.Date;
            reservations = reservations.Where(reservation => reservation.Date < lastDate);
        }

        var rows = await reservations
            .LeftJoin(
                context.Offices.AsNoTracking(),
                reservation => reservation.OfficeId,
                office => office.OfficeId,
                (reservation, office) => new { reservation, office })
            .LeftJoin(
                context.Rooms.AsNoTracking(),
                joined => joined.reservation.RoomId,
                room => room.RoomId,
                (joined, room) => new { joined.reservation, joined.office, room })
            .OrderByDescending(row => row.reservation.Date)
            .Select(row => new
            {
                row.reservation.ReservationId,
                row.reservation.OfficeId,
                OfficeName = row.office != null ? row.office.Name : string.Empty,
                row.reservation.RoomId,
                RoomName = row.room != null ? row.room.Name : string.Empty,
                row.reservation.Date,
            })
            .Take(request.Limit + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Page<MyReservationView>.FromProbe(
            rows,
            request.Limit,
            row => new MyReservationView(
                ReservationIdentifier.From(row.ReservationId),
                OfficeIdentifier.From(row.OfficeId),
                row.OfficeName,
                RoomIdentifier.From(row.RoomId),
                row.RoomName,
                BookingDate.From(row.Date)),
            row => new ReservationCursor(row.Date));
    }
}
