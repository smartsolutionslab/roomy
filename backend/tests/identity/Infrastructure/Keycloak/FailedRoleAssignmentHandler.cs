using System.Net;
using System.Net.Http.Json;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Infrastructure.Keycloak;

internal sealed class FailedRoleAssignmentHandler(KeycloakSubjectIdentifier subject, Func<HttpResponseMessage> answerDelete)
    : HttpMessageHandler
{
    public List<string> DeletedPaths { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;

        if (path.EndsWith("/token", StringComparison.Ordinal))
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = "admin-token" }),
            });
        }

        if (request.Method == HttpMethod.Delete)
        {
            DeletedPaths.Add(path);
            return Task.FromResult(answerDelete());
        }

        if (path.EndsWith("/users", StringComparison.Ordinal))
        {
            var created = new HttpResponseMessage(HttpStatusCode.Created);
            created.Headers.Location = new Uri(request.RequestUri, $"users/{subject.Value}");
            return Task.FromResult(created);
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }
}
