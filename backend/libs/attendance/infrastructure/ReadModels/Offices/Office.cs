namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Offices;

public sealed class Office
{
    public const int InitialNameVersion = 0;

    public required Guid OfficeId { get; init; }

    public required Guid CompanyId { get; init; }

    public required string Name { get; set; }

    public int NameVersion { get; set; }

    public void ApplyName(string name, int version)
    {
        if (version < NameVersion) return;

        Name = name;
        NameVersion = version;
    }
}
