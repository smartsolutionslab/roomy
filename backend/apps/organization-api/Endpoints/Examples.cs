namespace SmartSolutionsLab.Roomy.Organization.Api.Endpoints;

internal static class Examples
{
    public const string OfficeName = "Berlin";
    public const string RoomName = "Aquarium";
    public const string Email = "ada.lovelace@example.com";

    private const string Location = "Alexanderplatz 1, 10178 Berlin";

    public static readonly Request.CreateOffice CreateOffice = new(OfficeName, Location);

    public static readonly Request.RenameOffice RenameOffice = new(OfficeName);

    public static readonly Request.RelocateOffice RelocateOffice = new(Location);

    public static readonly Request.AddRoom AddRoom = new(RoomName, Capacity: 8);

    public static readonly Request.RenameRoom RenameRoom = new(RoomName);

    public static readonly Response.Room Room = new(new Guid("0199a0b0-0000-7000-8000-000000000201"), RoomName, Capacity: 8);

    public static readonly Response.Office Office =
        new(new Guid("0199a0b0-0000-7000-8000-000000000101"), OfficeName, Location, Room.Capacity, [Room]);

    public static readonly Response.Office EmptyOffice = Office with { Capacity = 0, Rooms = [] };

    public static readonly Request.HireEmployee HireEmployee = new("Ada Lovelace", Email, "Employee", "change-me-soon");

    public static readonly Response.HiredEmployee HiredEmployee =
        new(
            new Guid("0199a0b0-0000-7000-8000-000000000301"),
            new Guid("0199a0b0-0000-7000-8000-000000000501"),
            "Provisioning");
}
