using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;

namespace SmartSolutionsLab.Roomy.Attendance.Application.Commands;

public sealed record ReservedPlace(ReservationIdentifier Reservation, OfficeIdentifier Office);
