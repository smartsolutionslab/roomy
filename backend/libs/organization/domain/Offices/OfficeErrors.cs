using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Offices;

public static class OfficeErrors
{
    public static Error NotFound(OfficeIdentifier office) =>
        Error.NotFound("office.not_found", $"No office exists with identifier '{office}'.");

    public static Error NameTaken(OfficeName name) =>
        Error.Conflict("office.name_taken", $"An office named '{name}' already exists.");

    public static Error RoomNameTaken(RoomName name) =>
        Error.Conflict("office.room_name_taken", $"A room named '{name}' already exists in this office.");

    public static Error RoomNotFound(RoomIdentifier room) =>
        Error.NotFound("office.room_not_found", $"No room with identifier '{room}' exists in this office.");
}
