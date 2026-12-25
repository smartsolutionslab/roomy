using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;

namespace SmartSolutionsLab.Roomy.Attendance.Application.Commands;

public sealed record ReservePlace(
    CompanyIdentifier Company,
    EmployeeIdentifier Employee,
    EmployeeIdentifier Actor,
    RoomIdentifier Room,
    BookingDate Date,
    bool ActorIsAdmin) : ICommand<ReservedPlace>;
