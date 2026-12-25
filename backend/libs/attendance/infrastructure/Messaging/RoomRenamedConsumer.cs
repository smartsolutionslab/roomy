using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Rooms;
using SmartSolutionsLab.Roomy.Contracts.Organization;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence.EfCore;

namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.Messaging;

public sealed class RoomRenamedConsumer(AttendanceDbContext context)
{
    public Task Handle(RoomRenamed message, CancellationToken cancellationToken) =>
        context.UpsertAsync(
            message.RoomId,
            () => new Room
            {
                RoomId = message.RoomId,
                OfficeId = message.OfficeId,
                CompanyId = message.CompanyId,
                Capacity = message.Capacity,
                Name = message.Name,
                NameVersion = message.NameVersion,
            },
            room => room.ApplyName(message.Name, message.NameVersion),
            cancellationToken);
}
