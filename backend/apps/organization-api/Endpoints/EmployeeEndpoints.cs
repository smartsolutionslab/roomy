using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Application.Queries;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.SharedKernel.Guards;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Search;
using SmartSolutionsLab.Roomy.Web.Http;
namespace SmartSolutionsLab.Roomy.Organization.Api.Endpoints;

public static class EmployeeEndpoints
{
    public static IEndpointRouteBuilder MapEmployeeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/employees", HireEmployeeAsync)
            .RequireAdministrator()
            .WithName("HireEmployee")
            .WithRequestExample(Examples.HireEmployee)
            .Produces<Response.HiredEmployee>(StatusCodes.Status202Accepted)
            .WithResponseExample(StatusCodes.Status202Accepted, Examples.HiredEmployee)
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status409Conflict, EmployeeErrors.EmailTaken(WorkEmail.From(Examples.Email)));
        endpoints.MapGet("/employees", ListEmployeesAsync)
            .RequireAdministrator()
            .WithName("ListEmployees")
            .Produces<Response.Page.Employee>()
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status403Forbidden);

        return endpoints;
    }

    private static async Task<IResult> HireEmployeeAsync(
        Request.HireEmployee request,
        ICommandHandler<HireEmployee, HiredEmployee> commandHandler,
        CancellationToken cancellationToken)
    {
        var command = new HireEmployee(
            RequestField.Parse(request.DisplayName, EmployeeName.From),
            RequestField.Parse(request.Email, WorkEmail.From),
            RequestField.Parse(request.Role, role => Ensure.That(role).IsEnum<EmployeeRole>().Value),
            RequestField.Parse(request.InitialPassword, password => Ensure.That(password).IsNotNullOrWhiteSpace().Value));
        var result = await commandHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure) return result.Error.ToHttpResult();

        var hired = result.Value;
        return Results.Accepted($"/employees/{hired.Employee.Value}", hired.ToResponse());
    }

    private static async Task<IResult> ListEmployeesAsync(
        string? q,
        string? cursor,
        int? limit,
        IQueryHandler<ListEmployees, Page<EmployeeListItem>> queryHandler,
        CancellationToken cancellationToken)
    {
        var query = new ListEmployees(SearchTerm.From(q), PageRequest.From(cursor, limit));
        var result = await queryHandler.HandleAsync(query, cancellationToken);

        return result.ToOk(employees => employees.ToResponse());
    }
}
