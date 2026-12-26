namespace SmartSolutionsLab.Roomy.Attendance.Api;

public sealed class AttendanceApiOptions
{
    public const string SectionName = "Attendance";

    public Guid CompanyId { get; init; }

    public string? TimeZone { get; init; }
}
