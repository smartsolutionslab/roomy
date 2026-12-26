namespace SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Employees;

internal sealed record EmployeeSearchCursor(double Similarity, string Name, Guid EmployeeId);
