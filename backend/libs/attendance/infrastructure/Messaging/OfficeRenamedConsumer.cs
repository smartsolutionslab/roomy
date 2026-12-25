using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Offices;
using SmartSolutionsLab.Roomy.Contracts.Organization;
using SmartSolutionsLab.Roomy.Infrastructure.Persistence.EfCore;

namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.Messaging;

public sealed class OfficeRenamedConsumer(AttendanceDbContext context)
{
    public Task Handle(OfficeRenamed message, CancellationToken cancellationToken) =>
        context.UpsertAsync(
            message.OfficeId,
            () => new Office
            {
                OfficeId = message.OfficeId,
                CompanyId = message.CompanyId,
                Name = message.Name,
                NameVersion = message.NameVersion,
            },
            office => office.ApplyName(message.Name, message.NameVersion),
            cancellationToken);
}
