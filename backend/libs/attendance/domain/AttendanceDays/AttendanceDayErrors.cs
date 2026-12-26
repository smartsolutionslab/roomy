using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;

public static class AttendanceDayErrors
{
    private const string NotAuthorizedCode = "not_authorized";

    public static Error NotBookable() =>
        Error.Validation("not_bookable", "Only working days within the next two weeks can be reserved.");

    public static Error AlreadyReservedToday() =>
        Error.Conflict("already_reserved_today", "The employee already holds a reservation for this day.");

    public static Error RoomFull() =>
        Error.Conflict("room_full", "The room has no remaining places for this day.");

    public static Error ReservationNotFound() =>
        Error.NotFound("reservation_not_found", "No such reservation for this day.");

    public static Error PastImmutable() =>
        Error.Validation("past_immutable", "A reservation in the past cannot be cancelled.");

    public static Error NotAuthorizedToReserve() =>
        Error.Forbidden(NotAuthorizedCode, "Only an administrator may reserve on behalf of another employee.");

    public static Error NotAuthorizedToCancel() =>
        Error.Forbidden(NotAuthorizedCode, "Only an administrator may cancel another employee's reservation.");
}
