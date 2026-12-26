using System.Security.Claims;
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
            .ProducesError(StatusCodes.Status401Unauthorized)
            .ProducesError(StatusCodes.Status404NotFound);
        return endpoints;
    }

    private static async Task<IResult> GetCurrentAccountAsync(ClaimsPrincipal principal, IUserRepository users, CancellationToken cancellationToken)
    {
        var subject = principal.Subject();
        if (subject.IsFailure) return subject.Error.ToHttpResult();

        var keycloakSubjectOfPrincipal = KeycloakSubjectIdentifier.From(subject.Value);
        var userByPrincipal = await users.GetByKeycloakSubjectAsync(keycloakSubjectOfPrincipal, cancellationToken);

        return userByPrincipal.ToOk(user => user.ToAccount());
    }
}
