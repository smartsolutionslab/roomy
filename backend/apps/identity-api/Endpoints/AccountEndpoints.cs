using System.Security.Claims;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Identity.Application.Queries;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Web.Http;
namespace SmartSolutionsLab.Roomy.Identity.Api.Endpoints;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/account/me", GetCurrentAccountAsync)
            .RequireAuthorization()
            .WithName("GetCurrentAccount")
            .Produces<Response.Account>()
            .WithResponseExample(StatusCodes.Status200OK, Examples.Account)
            .ProducesError(StatusCodes.Status401Unauthorized)
            .ProducesError(StatusCodes.Status404NotFound, UserErrors.NotFound(KeycloakSubjectIdentifier.From(Examples.UnknownUser)));
        return endpoints;
    }

    private static async Task<IResult> GetCurrentAccountAsync(
        ClaimsPrincipal principal,
        IQueryHandler<GetCurrentAccount, User> queryHandler,
        CancellationToken cancellationToken)
    {
        var subject = principal.Subject();
        if (subject.IsFailure) return subject.Error.ToHttpResult();

        var query = new GetCurrentAccount(KeycloakSubjectIdentifier.From(subject.Value));
        var result = await queryHandler.HandleAsync(query, cancellationToken);

        return result.ToOk(user => user.ToAccount());
    }
}
