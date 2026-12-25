using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;

namespace SmartSolutionsLab.Roomy.Attendance.Application.Ports;

public sealed record RoomDirectoryEntry(RoomReference Room, RoomCapacity Capacity);
