namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Rooms;

public sealed class Room
{
    public const int InitialNameVersion = 0;

    public required Guid RoomId { get; init; }

    public required Guid OfficeId { get; init; }

    public required Guid CompanyId { get; init; }

    public required int Capacity { get; set; }

    public required string Name { get; set; }

    public int NameVersion { get; set; }

    public void ApplyName(string name, int version)
    {
        if (version < NameVersion) return;

        Name = name;
        NameVersion = version;
    }
}
