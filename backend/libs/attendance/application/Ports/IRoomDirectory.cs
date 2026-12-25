using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Attendance.Application.Ports;

public interface IRoomDirectory
{
    Task<Result<RoomDirectoryEntry>> FindAsync(RoomIdentifier room, CancellationToken cancellationToken);
}
