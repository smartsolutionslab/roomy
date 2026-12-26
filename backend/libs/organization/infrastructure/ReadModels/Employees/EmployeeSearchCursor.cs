namespace SmartSolutionsLab.Roomy.Organization.Infrastructure.ReadModels.Employees;

internal sealed record EmployeeSearchCursor(double Similarity, string Name, Guid Identifier);
