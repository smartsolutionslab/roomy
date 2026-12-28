namespace SmartSolutionsLab.Roomy.Attendance.Api.Endpoints;

internal static class Examples
{
    private const string OfficeName = "Berlin";
    private const string RoomName = "Aquarium";

    private static readonly Guid office = new("0199a0b0-0000-7000-8000-000000000101");
    private static readonly Guid room = new("0199a0b0-0000-7000-8000-000000000201");
    private static readonly Guid employee = new("0199a0b0-0000-7000-8000-000000000301");
    private static readonly Guid reservation = new("0199a0b0-0000-7000-8000-000000000401");
    private static readonly DateOnly date = new(2027, 1, 4);

    public static readonly Request.Reserve Reserve = new(room, date);

    public static readonly Response.Reservation Reservation = new(reservation, office, room, date, employee);

    public static readonly Response.Page.MyReservation MyReservations =
        new([new Response.MyReservation(reservation, office, OfficeName, room, RoomName, date)], NextCursor: null);

    public static readonly Response.BookableRoom[] BookableRooms = [new(office, OfficeName, room, RoomName, Capacity: 8)];

    public static readonly Response.OccupancyDay[] Occupancy =
    [
        new(
            date,
            new Response.OfficeOccupancy(office, OfficeName, Occupied: 1, Capacity: 8, IsFull: false),
            [
                new Response.RoomOccupancy(
                    room, RoomName, Occupied: 1, Capacity: 8, IsFull: false, [new Response.Occupant(employee, "Ada Lovelace")]),
            ]),
    ];
}
