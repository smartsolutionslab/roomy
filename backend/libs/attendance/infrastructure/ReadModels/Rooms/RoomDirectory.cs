using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Roomy.Attendance.Application.Ports;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Rooms;

public sealed class RoomDirectory(AttendanceDbContext context) : IRoomDirectory
{
    public async Task<Result<RoomDirectoryEntry>> FindAsync(RoomIdentifier room, CancellationToken cancellationToken)
    {
        var known = await context.Rooms
            .Where(candidate => candidate.RoomId == room.Value)
            .Select(candidate => new { candidate.OfficeId, candidate.Capacity })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return known is null
            ? AttendanceReadModelErrors.UnknownRoom()
            : new RoomDirectoryEntry(
                RoomReference.From(OfficeIdentifier.From(known.OfficeId), room),
                RoomCapacity.From(known.Capacity));
    }
}
