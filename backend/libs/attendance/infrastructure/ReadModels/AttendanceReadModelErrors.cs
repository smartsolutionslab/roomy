using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels;

internal static class AttendanceReadModelErrors
{
    public static Error UnknownOffice() =>
        Error.NotFound("unknown_office", "The office is not known to the attendance service yet.");

    public static Error UnknownRoom() =>
        Error.NotFound("unknown_room", "The room is not known to the attendance service yet.");

    public static Error UnknownEmployee() =>
        Error.NotFound("unknown_employee", "The user is not known to the attendance service yet.");
}
