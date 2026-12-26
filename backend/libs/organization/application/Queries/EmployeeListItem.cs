using SmartSolutionsLab.Roomy.Organization.Domain.Employees;

namespace SmartSolutionsLab.Roomy.Organization.Application.Queries;

public sealed record EmployeeListItem(EmployeeIdentifier Employee, EmployeeName Name);
