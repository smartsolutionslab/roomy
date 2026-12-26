namespace SmartSolutionsLab.Roomy.Organization.Api.Endpoints.Response.Page;

internal sealed record Employee(
    IReadOnlyList<Response.Employee> Items,
    string? NextCursor);
