using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Identity.Application.Commands;
using SmartSolutionsLab.Roomy.Identity.Application.Queries;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.Web.Http;
namespace SmartSolutionsLab.Roomy.Identity.Api.Endpoints;

public static class AdminUserEndpoints
{
    public static IEndpointRouteBuilder MapAdminUserEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/admin/users", ListAccountsAsync)
            .RequireAdministrator()
            .WithName("ListUsers")
            .Produces<Response.Page.AdminUser>()
            .ProducesError(StatusCodes.Status400BadRequest);
        endpoints.MapGet("/admin/users/{userId:guid}", GetAccountAsync)
            .RequireAdministrator()
            .WithName("GetUser")
            .Produces<Response.AdminUser>()
            .WithResponseExample(StatusCodes.Status200OK, Examples.AdminUser)
            .ProducesError(StatusCodes.Status404NotFound, UserErrors.NotFound(UserIdentifier.From(Examples.UnknownUser)));
        endpoints.MapPost("/admin/users/{userId:guid}:grant-administrator", GrantAdministratorAsync)
            .RequireAdministrator()
            .WithName("GrantAdministrator")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesError(StatusCodes.Status404NotFound, UserErrors.NotFound(UserIdentifier.From(Examples.UnknownUser)));

        return endpoints;
    }

    private static async Task<IResult> ListAccountsAsync(
        string? cursor,
        int? limit,
        IQueryHandler<ListUsers, Page<User>> queryHandler,
        CancellationToken cancellationToken)
    {
        var query = new ListUsers(PageRequest.From(cursor, limit));
        var result = await queryHandler.HandleAsync(query, cancellationToken);

        return result.ToOk(page => page.ToResponse());
    }

    private static async Task<IResult> GetAccountAsync(
        Guid userId,
        IQueryHandler<GetUser, User> queryHandler,
        CancellationToken cancellationToken)
    {
        var query = new GetUser(UserIdentifier.From(userId));
        var result = await queryHandler.HandleAsync(query, cancellationToken);

        return result.ToOk(user => user.ToAdminUser());
    }

    private static async Task<IResult> GrantAdministratorAsync(
        Guid userId,
        ICommandHandler<GrantAdministrator> commandHandler,
        CancellationToken cancellationToken)
    {
        var command = new GrantAdministrator(UserIdentifier.From(userId));
        var result = await commandHandler.HandleAsync(command, cancellationToken);

        return result.ToNoContent();
    }
}
